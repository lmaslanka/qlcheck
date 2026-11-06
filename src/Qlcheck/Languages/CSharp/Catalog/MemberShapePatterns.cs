// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Qlcheck.Languages.CSharp.Catalog;

// Rows about how a type's members are declared (plan 12).
internal static class MemberShapePatterns
{
    private const string GetPrefix = "Get";

    private const string TasksNamespace = "System.Threading.Tasks";

    // Methods a language pattern or the runtime calls by name, so they cannot become properties.
    private static readonly HashSet<string> PatternMethods = new(StringComparer.Ordinal)
    {
        "GetEnumerator", "GetAsyncEnumerator", "GetAwaiter", "GetResult", "GetHashCode", "GetType", "GetPinnableReference",
    };

    // Like CA1024: a non-private `GetX()` with no parameters that returns a value is a property, unless it overrides or
    // implements a member, returns an array, a task or an iterator, or its type already has a member `X`.
    public static void PreferProperty(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.MethodDeclaration))
        {
            var method = (MethodDeclarationSyntax)node;
            var name = method.Identifier.Text;
            if (PropertyName(name) is not { } property
                || PatternMethods.Contains(name)
                || method.ParameterList.Parameters.Count > 0
                || method.TypeParameterList is not null
                || method.DescendantNodes().Any(child => child.IsKind(SyntaxKind.YieldReturnStatement))
                || ctx.Model.GetDeclaredSymbol(method) is not { } symbol
                || !IsPlainGetter(symbol)
                || symbol.ContainingType.GetMembers(property).Length > 0)
            {
                continue;
            }

            ctx.Report(id, method.Identifier, $"Make `{name}()` a property `{property}`.");
        }
    }

    // Like Sonar's S4059: a property `X` declared beside a method `GetX` in the same type.
    public static void PropertyNotGetMethod(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Tree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>())
        {
            var getters = node.Members.OfType<MethodDeclarationSyntax>()
                .Select(method => method.Identifier.Text)
                .Where(name => PropertyName(name) is not null)
                .ToHashSet(StringComparer.Ordinal);
            foreach (var property in node.Members.OfType<PropertyDeclarationSyntax>())
            {
                var getter = GetPrefix + property.Identifier.Text;
                if (getters.Contains(getter))
                {
                    ctx.Report(id, property.Identifier, $"Rename it or the method `{getter}`.");
                }
            }
        }
    }

    // Like Sonar's S2225: a `ToString()` override that returns null, which callers that format or concatenate it do
    // not expect.
    public static void ToStringNotNull(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.MethodDeclaration))
        {
            var method = (MethodDeclarationSyntax)node;
            if (method is not { Identifier.Text: "ToString", ParameterList.Parameters.Count: 0 } || !method.Modifiers.Any(SyntaxKind.OverrideKeyword))
            {
                continue;
            }

            var returned = method.ExpressionBody is { } arrow
                ? [arrow.Expression]
                : method.Body?.DescendantNodes(child => child is not (AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax))
                    .OfType<ReturnStatementSyntax>()
                    .Select(statement => statement.Expression)
                    .OfType<ExpressionSyntax>() ?? [];
            foreach (var expression in returned.Where(IsNull))
            {
                ctx.Report(id, expression, "Return `string.Empty` or a description instead.");
            }
        }
    }

    // `null`, `default` or `default(string)`, also behind `!` or parentheses.
    private static bool IsNull(ExpressionSyntax expression) =>
        expression switch
        {
            PostfixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.SuppressNullableWarningExpression } suppressed => IsNull(suppressed.Operand),
            ParenthesizedExpressionSyntax parenthesized => IsNull(parenthesized.Expression),
            DefaultExpressionSyntax => true,
            _ => expression.IsKind(SyntaxKind.NullLiteralExpression) || expression.IsKind(SyntaxKind.DefaultLiteralExpression),
        };

    // `GetName` gives `Name`; `Get`, `Getter` and `get_Name` give null.
    private static string? PropertyName(string method) =>
        method.Length > GetPrefix.Length && method.StartsWith(GetPrefix, StringComparison.Ordinal) && char.IsUpper(method[GetPrefix.Length])
            ? method[GetPrefix.Length..]
            : null;

    private static bool IsPlainGetter(IMethodSymbol method) =>
        method.DeclaredAccessibility != Accessibility.Private
        && !method.ReturnsVoid
        && !method.IsOverride
        && method.ExplicitInterfaceImplementations.IsEmpty
        && !ImplementsInterface(method)
        && method.ReturnType is not IArrayTypeSymbol
        && method.ReturnType.ContainingNamespace?.ToDisplayString() != TasksNamespace;

    private static bool ImplementsInterface(IMethodSymbol method) =>
        method.ContainingType.AllInterfaces
            .SelectMany(item => item.GetMembers(method.Name))
            .Any(member => SymbolEqualityComparer.Default.Equals(method.ContainingType.FindImplementationForInterfaceMember(member), method));
}
