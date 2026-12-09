// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// Rows about equality: how values are compared and how types define it (plan 12).
internal static class EqualityPatterns
{
    private const string EqualsName = "Equals";

    private const string GetHashCodeName = "GetHashCode";

    private const string EquatableName = "System.IEquatable`1";

    private static readonly HashSet<string> ComparableNames = new(StringComparer.Ordinal) { "System.IComparable", "System.IComparable`1" };

    private static readonly (string Name, string Shown)[] EqualityOperators =
    [
        (WellKnownMemberNames.EqualityOperatorName, "`==`"), (WellKnownMemberNames.InequalityOperatorName, "`!=`"),
    ];

    private const string ToleranceDetail = "Compare the difference with a tolerance instead.";

    // equatable-sealed's message where records (C# 9) do not compile (plan 36).
    private const string EquatableSealedBeforeRecordsMessage = "Seal this class: it implements `IEquatable<T>`, and a subclass that adds state cannot keep `Equals` symmetric (`a.Equals(b)` true, `b.Equals(a)` false). If it is meant to be subclassed, make `Equals` return false when `GetType()` differs.";

    // Like Sonar's S1244: `==` or `!=` on float or double operands, which rounding makes unreliable. A comparison
    // with a constant NaN is no-nan-compare's (plan 24b, D8): a tolerance cannot help there.
    public static void FloatEquality(WalkContext ctx, string id)
    {
        foreach (var kind in new[] { SyntaxKind.EqualsExpression, SyntaxKind.NotEqualsExpression })
        {
            foreach (var node in ctx.Nodes(kind))
            {
                if (node is BinaryExpressionSyntax binary
                    && NanComparePattern.FloatOperandType(ctx.Model, binary) is not null
                    && !NanComparePattern.HasNanOperand(ctx.Model, binary))
                {
                    ctx.Report(id, binary, ToleranceDetail);
                }
            }
        }
    }

    // `base.Equals(...)` or `base.GetHashCode()` inside an Equals or GetHashCode override, where the base method is
    // object's: reference equality, which the override exists to replace.
    public static void NoBaseEquals(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.InvocationExpression))
        {
            if (node is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Expression: BaseExpressionSyntax, Name.Identifier.Text: EqualsName or GetHashCodeName } } invocation
                && invocation.FirstAncestorOrSelf<MethodDeclarationSyntax>() is { Identifier.Text: EqualsName or GetHashCodeName } method
                && method.Modifiers.Any(SyntaxKind.OverrideKeyword)
                && ctx.Model.GetSymbolInfo(invocation).Symbol is IMethodSymbol { ContainingType.SpecialType: SpecialType.System_Object })
            {
                ctx.Report(id, invocation);
            }
        }
    }

    // A null check and an empty check of the same string, joined: `s == null || s.Length == 0`, or the negation
    // `s != null && s != ""`.
    public static void PreferIsNullOrEmpty(WalkContext ctx, string id)
    {
        foreach (var (kind, negated) in new[] { (SyntaxKind.LogicalOrExpression, false), (SyntaxKind.LogicalAndExpression, true) })
        {
            foreach (var node in ctx.Nodes(kind))
            {
                var binary = (BinaryExpressionSyntax)node;
                if (NullCheck(binary.Left, negated) is { } text
                    && EmptyCheck(binary.Right, negated) is { } checkedText
                    && SyntaxFactory.AreEquivalent(text, checkedText)
                    && ctx.Model.GetTypeInfo(text).Type?.SpecialType == SpecialType.System_String)
                {
                    var call = $"string.IsNullOrEmpty({text})";
                    ctx.Report(id, node, $"Use `{(negated ? "!" : string.Empty)}{call}`.");
                }
            }
        }
    }

    // Like Sonar's S3897: a public `Equals(T)` on a class or struct `T` that does not implement `IEquatable<T>`, so
    // generic collections never call it.
    public static void TypedEqualsInterface(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.MethodDeclaration))
        {
            if (ctx.Model.GetDeclaredSymbol(node) is IMethodSymbol { Name: EqualsName, IsStatic: false, DeclaredAccessibility: Accessibility.Public, ReturnType.SpecialType: SpecialType.System_Boolean, Parameters: [var other] } method
                && method.ContainingType is { IsRecord: false } type
                && SymbolEqualityComparer.Default.Equals(other.Type.OriginalDefinition, type.OriginalDefinition)
                && !IsEquatable(type))
            {
                ctx.Report(id, ((MethodDeclarationSyntax)node).Identifier, $"Implement `IEquatable<{type.Name}>`.");
            }
        }
    }

    // Like Sonar's S1698: `==` or `!=` that compares references, on a class that overrides `Equals` and so has a
    // value equality the operator skips. A comparison with null is fine.
    public static void UseEqualsNotOperator(WalkContext ctx, string id)
    {
        foreach (var kind in new[] { SyntaxKind.EqualsExpression, SyntaxKind.NotEqualsExpression })
        {
            foreach (var node in ctx.Nodes(kind))
            {
                var binary = (BinaryExpressionSyntax)node;
                if (ctx.Model.GetSymbolInfo(binary).Symbol is IMethodSymbol { MethodKind: MethodKind.BuiltinOperator, Parameters: [{ Type.SpecialType: SpecialType.System_Object }, _] }
                    && !IsNullLiteral(binary.Left) && !IsNullLiteral(binary.Right)
                    && (OverridesEquals(ctx.Model.GetTypeInfo(binary.Left).Type) ?? OverridesEquals(ctx.Model.GetTypeInfo(binary.Right).Type)) is { } type)
                {
                    ctx.Report(id, node, $"`{type.Name}` overrides `Equals`; call it, or `ReferenceEquals` if identity is meant.");
                }
            }
        }
    }

    private static bool IsNullLiteral(ExpressionSyntax expression) =>
        expression.IsKind(SyntaxKind.NullLiteralExpression) || expression.IsKind(SyntaxKind.DefaultLiteralExpression);

    // The class itself, when it or a base other than object overrides `Equals(object)`.
    private static ITypeSymbol? OverridesEquals(ITypeSymbol? type)
    {
        for (var current = type as INamedTypeSymbol; current is { TypeKind: TypeKind.Class, SpecialType: not SpecialType.System_Object }; current = current.BaseType)
        {
            if (current.GetMembers(EqualsName).OfType<IMethodSymbol>().Any(method => method is { IsOverride: true, Parameters: [{ Type.SpecialType: SpecialType.System_Object }] }))
            {
                return type;
            }
        }

        return null;
    }

    // equatable-sealed (plan 27, D4): a class implementing `IEquatable<Self>` that is not sealed (on any part),
    // abstract, static, a record or `private` (seal-private-class reports those), and that no source type derives from
    // (sealing would not compile). Generated files are skipped. Finding on the identifier of the first declaration.
    // Below C# 9 there are no records, so the message offers a `GetType()` check instead (plan 36).
    public static void EquatableSealed(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        var message = CSharpFeatures.Allow(ctx, CSharpFeatures.Records) ? ctx.Message(id) : EquatableSealedBeforeRecordsMessage;

        foreach (var node in ctx.Nodes(SyntaxKind.ClassDeclaration))
        {
            var declaration = (ClassDeclarationSyntax)node;
            if (ctx.Model.GetDeclaredSymbol(declaration) is { } type
                && type.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() == declaration
                && ShouldBeSealed(ctx.Model.Compilation, type))
            {
                ctx.ReportCustom(id, declaration.Identifier, message);
            }
        }
    }

    // equatable-value-type (plan 27, D5): a struct, not a `record struct` or `ref struct`, whose declaration part holds
    // `override bool Equals(object)` and which does not implement `IEquatable<Self>`. A struct with a public
    // `Equals(Self)` is left to typed-equals-interface. Generated files are skipped. Finding on the identifier of the
    // part holding the override.
    public static void EquatableValueType(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        foreach (var node in ctx.Nodes(SyntaxKind.StructDeclaration))
        {
            var declaration = (StructDeclarationSyntax)node;
            if (declaration.Members.OfType<MethodDeclarationSyntax>().Any(method => ctx.Model.GetDeclaredSymbol(method) is { } symbol && IsObjectEqualsOverride(symbol))
                && ctx.Model.GetDeclaredSymbol(declaration) is { IsRefLikeType: false } type
                && LacksTypedEquality(type))
            {
                ctx.Report(id, declaration.Identifier);
            }
        }
    }

    private static bool IsObjectEqualsOverride(IMethodSymbol method) =>
        method is { Name: EqualsName, IsOverride: true, Parameters: [{ Type.SpecialType: SpecialType.System_Object }] };

    private static bool LacksTypedEquality(INamedTypeSymbol type) => !IsEquatable(type) && !HasTypedEquals(type);

    private static bool HasTypedEquals(INamedTypeSymbol type) =>
        type.GetMembers(EqualsName).OfType<IMethodSymbol>()
            .Any(method => method is { DeclaredAccessibility: Accessibility.Public, Parameters: [var parameter] } && SymbolEqualityComparer.Default.Equals(parameter.Type, type));

    // comparable-equals (plan 27): a class or struct, not a record, that itself declares `IComparable` or
    // `IComparable<T>` and lacks an `Equals(object)` override or user-defined `==`/`!=`, on the type or a base (not
    // `object` or `ValueType`). Ordering operators are not required. Generated files are skipped. Finding on the
    // identifier of the part whose base list names the interface; the detail lists what is missing.
    public static void ComparableEquals(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        foreach (var node in ctx.Nodes(SyntaxKind.ClassDeclaration).Concat(ctx.Nodes(SyntaxKind.StructDeclaration)))
        {
            var declaration = (TypeDeclarationSyntax)node;
            if (declaration.BaseList?.Types.Any(type => IsComparable(ctx.Model.GetTypeInfo(type.Type).Type)) == true
                && ctx.Model.GetDeclaredSymbol(declaration) is { } type
                && MissingEquality(type) is { Count: > 0 } missing)
            {
                ctx.Report(id, declaration.Identifier, $"Missing: {string.Join(", ", missing)}.");
            }
        }
    }

    private static bool IsComparable(ITypeSymbol? type) =>
        type is not null && ComparableNames.Contains(Symbols.QualifiedName(type));

    private static List<string> MissingEquality(INamedTypeSymbol type)
    {
        var members = OwnAndBaseMembers(type).ToList();
        var missing = new List<string>();
        if (!members.Exists(IsObjectEqualsOverride))
        {
            missing.Add("`Equals(object)`");
        }

        foreach (var (name, shown) in EqualityOperators)
        {
            if (!members.Exists(method => method is { MethodKind: MethodKind.UserDefinedOperator } && method.Name == name))
            {
                missing.Add(shown);
            }
        }

        return missing;
    }

    // The methods of the type and its bases up to, not including, `object` and `ValueType`.
    private static IEnumerable<IMethodSymbol> OwnAndBaseMembers(INamedTypeSymbol type)
    {
        for (var current = type; current is { SpecialType: not (SpecialType.System_Object or SpecialType.System_ValueType) }; current = current.BaseType)
        {
            foreach (var method in current.GetMembers().OfType<IMethodSymbol>())
            {
                yield return method;
            }
        }
    }

    private static bool ShouldBeSealed(Compilation compilation, INamedTypeSymbol type) =>
        type is { IsSealed: false, IsAbstract: false, IsStatic: false, DeclaredAccessibility: not Accessibility.Private }
        && IsEquatable(type)
        && !SourceTypes.HasSubclass(compilation, type);

    private static bool IsEquatable(INamedTypeSymbol type) =>
        type.AllInterfaces.Any(item => Symbols.QualifiedName(item) == EquatableName && SymbolEqualityComparer.Default.Equals(item.TypeArguments[0], type));

    // `x == null` or `x is null`; negated, `x != null` or `x is not null`.
    private static ExpressionSyntax? NullCheck(ExpressionSyntax expression, bool negated) =>
        expression switch
        {
            BinaryExpressionSyntax binary when binary.IsKind(negated ? SyntaxKind.NotEqualsExpression : SyntaxKind.EqualsExpression)
                && binary.Right.IsKind(SyntaxKind.NullLiteralExpression) => binary.Left,
            IsPatternExpressionSyntax { Pattern: ConstantPatternSyntax { Expression.RawKind: (int)SyntaxKind.NullLiteralExpression } } pattern when !negated => pattern.Expression,
            IsPatternExpressionSyntax { Pattern: UnaryPatternSyntax { Pattern: ConstantPatternSyntax { Expression.RawKind: (int)SyntaxKind.NullLiteralExpression } } } pattern when negated => pattern.Expression,
            _ => null,
        };

    // `x == ""`, `x == string.Empty` or `x.Length == 0`; negated, `!=` (or `x.Length > 0`). Gives `x`.
    private static ExpressionSyntax? EmptyCheck(ExpressionSyntax expression, bool negated)
    {
        if (expression is not BinaryExpressionSyntax binary)
        {
            return null;
        }

        var equality = binary.IsKind(negated ? SyntaxKind.NotEqualsExpression : SyntaxKind.EqualsExpression);
        if (equality && IsEmptyString(binary.Right))
        {
            return binary.Left;
        }

        var lengthTest = equality || (negated && binary.IsKind(SyntaxKind.GreaterThanExpression));
        return lengthTest
            && binary.Left is MemberAccessExpressionSyntax { Name.Identifier.Text: "Length" } length
            && binary.Right is LiteralExpressionSyntax { Token.ValueText: "0" }
            ? length.Expression
            : null;
    }

    private static bool IsEmptyString(ExpressionSyntax expression) =>
        expression is LiteralExpressionSyntax { RawKind: (int)SyntaxKind.StringLiteralExpression, Token.ValueText.Length: 0 }
            or MemberAccessExpressionSyntax { Expression: PredefinedTypeSyntax { Keyword.RawKind: (int)SyntaxKind.StringKeyword }, Name.Identifier.Text: "Empty" };
}
