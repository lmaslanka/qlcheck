// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// prefer-single (plan 18): a lookup that expects exactly one object but does not say so with `Single`.
// Shape a: First/FirstOrDefault (sync or async) whose predicate compares the element's key with `==`, alone or as an
// operand of a top-level `&&`. A key matches at most one object, so `First` only hides a duplicate.
// Shape b: a SingleOrDefault, FirstOrDefault or Find result of a reference type used as if it is always there: under
// `!`, dereferenced directly, or held in a local that is dereferenced and never null-tested or reassigned.
// One Finding per call, on the method name. The replacement is the Single form when it is certain: always for shape a,
// and for shape b on SingleOrDefault or on a FirstOrDefault that is also on a key. Test files are skipped (D2); Last
// is not a lookup by key (D5); value-type elements cannot show "used as if present" (D3).
internal static class PreferSinglePattern
{
    private const string FirstName = "First";

    private const string SingleName = "Single";

    private const string AsyncSuffix = "Async";

    private const string UsedAsPresent = "The result is used as if it is always there";

    // Calls that test their argument for null.
    private static readonly HashSet<string> NullGuards = new(StringComparer.Ordinal) { "ThrowIfNull", "Assert", "NotNull" };

    public static void Apply(WalkContext ctx, string id)
    {
        if (ctx.IsTestFile)
        {
            return;
        }

        foreach (var node in ctx.Nodes(SyntaxKind.InvocationExpression))
        {
            var invocation = (InvocationExpressionSyntax)node;
            if (Lookups.Kind(ctx.Model, invocation) is not { } kind || MethodName(invocation) is not { } name)
            {
                continue;
            }

            var key = kind is LookupKind.First or LookupKind.FirstOrDefault ? ComparedKey(ctx, invocation) : null;
            var present = kind is LookupKind.FirstOrDefault or LookupKind.SingleOrDefault or LookupKind.Find && IsUsedAsPresent(ctx, invocation);
            if (key is not null || present)
            {
                var (detail, replacement) = Advice(kind, name.ValueText, key, present);
                ctx.ReportCustom(id, name, $"{ctx.Message(id)} {detail}", replacement);
            }
        }
    }

    private static (string Detail, string? Replacement) Advice(LookupKind kind, string name, IPropertySymbol? key, bool present)
    {
        var suffix = name.EndsWith(AsyncSuffix, StringComparison.Ordinal) ? AsyncSuffix : string.Empty;
        var single = SingleName + suffix;
        return (key, present, kind) switch
        {
            ({ } keyed, true, _) => ($"`{keyed.Name}` is a key and the result is used as if it is always there: use `{single}`.", single),
            ({ } keyed, false, _) => ($"`{keyed.Name}` is a key, so at most one object matches: use `{SingleName + name[FirstName.Length..]}`.", SingleName + name[FirstName.Length..]),
            (null, _, LookupKind.SingleOrDefault) => ($"{UsedAsPresent}: use `{single}`.", single),
            (null, _, LookupKind.FirstOrDefault) => ($"{UsedAsPresent}: use `{SingleName}` if exactly one object can match, or `{FirstName}`.", null),
            _ => ($"{UsedAsPresent}: use `{SingleName}` with the same condition.", null),
        };
    }

    // The call's value, of a reference type, is put under `!`, dereferenced, or held in a local that is dereferenced
    // and never null-tested or reassigned.
    private static bool IsUsedAsPresent(WalkContext ctx, InvocationExpressionSyntax invocation)
    {
        ExpressionSyntax value = invocation;
        while (value.Parent is ParenthesizedExpressionSyntax or AwaitExpressionSyntax)
        {
            value = (ExpressionSyntax)value.Parent;
        }

        if (ctx.Model.GetTypeInfo(value).Type is not { IsReferenceType: true })
        {
            return false;
        }

        return value.Parent switch
        {
            EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax declarator } =>
                ctx.Model.GetDeclaredSymbol(declarator) is ILocalSymbol local && IsLocalUsedAsPresent(ctx, local, declarator),
            _ => IsDereference(value),
        };
    }

    private static bool IsDereference(ExpressionSyntax value) =>
        value.Parent is PostfixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.SuppressNullableWarningExpression }
        || value.Parent is MemberAccessExpressionSyntax member && member.Expression == value;

    private static bool IsLocalUsedAsPresent(WalkContext ctx, ILocalSymbol local, SyntaxNode declaration)
    {
        var body = declaration.Ancestors().FirstOrDefault(ancestor => ancestor is BaseMethodDeclarationSyntax or AccessorDeclarationSyntax or LocalFunctionStatementSyntax or AnonymousFunctionExpressionSyntax) ?? declaration.SyntaxTree.GetRoot();
        var uses = body.DescendantNodes()
            .OfType<IdentifierNameSyntax>()
            .Where(name => name.Identifier.ValueText == local.Name && SymbolEqualityComparer.Default.Equals(ctx.Model.GetSymbolInfo(name).Symbol, local))
            .ToList();
        return !uses.Exists(IsNullTestedOrWritten) && uses.Exists(IsDereference);
    }

    private static bool IsNullTestedOrWritten(IdentifierNameSyntax use) =>
        use.Parent switch
        {
            BinaryExpressionSyntax { RawKind: (int)SyntaxKind.EqualsExpression or (int)SyntaxKind.NotEqualsExpression or (int)SyntaxKind.CoalesceExpression } => true,
            IsPatternExpressionSyntax or ConditionalAccessExpressionSyntax => true,
            AssignmentExpressionSyntax assignment => assignment.Left == use,
            ArgumentSyntax { Parent.Parent: InvocationExpressionSyntax guard } => guard.Expression is MemberAccessExpressionSyntax member && NullGuards.Contains(member.Name.Identifier.ValueText),
            _ => false,
        };

    private static SyntaxToken? MethodName(InvocationExpressionSyntax invocation) =>
        invocation.Expression switch
        {
            MemberAccessExpressionSyntax member => member.Name.Identifier,
            SimpleNameSyntax simple => simple.Identifier,
            _ => null,
        };

    // The key property the call's predicate compares with `==`, or null.
    private static IPropertySymbol? ComparedKey(WalkContext ctx, InvocationExpressionSyntax invocation)
    {
        var lambda = invocation.ArgumentList.Arguments
            .Select(argument => argument.Expression)
            .OfType<LambdaExpressionSyntax>()
            .FirstOrDefault();
        var parameter = lambda switch
        {
            SimpleLambdaExpressionSyntax simple => simple.Parameter,
            ParenthesizedLambdaExpressionSyntax { ParameterList.Parameters: [var only] } => only,
            _ => null,
        };
        if (parameter is null || lambda?.ExpressionBody is not { } body || ctx.Model.GetDeclaredSymbol(parameter) is not { } element)
        {
            return null;
        }

        return KeyComparisons(body)
            .Select(side => KeyOf(ctx, element, side))
            .FirstOrDefault(key => key is not null);
    }

    // The two sides of each `==` in the body, looking through a top-level `&&`.
    private static IEnumerable<ExpressionSyntax> KeyComparisons(ExpressionSyntax body) =>
        body switch
        {
            BinaryExpressionSyntax { RawKind: (int)SyntaxKind.LogicalAndExpression } and => KeyComparisons(and.Left).Concat(KeyComparisons(and.Right)),
            BinaryExpressionSyntax { RawKind: (int)SyntaxKind.EqualsExpression } equals => [equals.Left, equals.Right],
            ParenthesizedExpressionSyntax parenthesized => KeyComparisons(parenthesized.Expression),
            _ => [],
        };

    // `x.P` where `x` is the lambda's parameter and `P` is a key of its type.
    private static IPropertySymbol? KeyOf(WalkContext ctx, IParameterSymbol element, ExpressionSyntax side) =>
        side is MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax receiver } access
        && SymbolEqualityComparer.Default.Equals(ctx.Model.GetSymbolInfo(receiver).Symbol, element)
        && ctx.Model.GetSymbolInfo(access).Symbol is IPropertySymbol property
        && Lookups.IsKey(element.Type, property)
            ? property
            : null;
}
