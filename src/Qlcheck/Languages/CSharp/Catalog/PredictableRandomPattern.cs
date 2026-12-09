// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using Qlcheck.Languages.CSharp.Catalog.Queries;
using Qlcheck.Secrets;

namespace Qlcheck.Languages.CSharp.Catalog;

// unpredictable-random (plan 35 D6-D8): a call to a `System.Random` method (by qualified name, so `Random.Shared` and
// subclasses count and a user `Random` does not) whose value must not be guessed, judged by
// `SecretNames.IsUnguessable` on a name:
// 1. the slot the value lands in (`SecretSlots.NameOf`), climbing parentheses, casts, `+ - * %`, `ToString`,
//    interpolation holes, `string.Concat`/`Join`, `new string` and `Convert`'s text encoders; landing in a plainly
//    named local, that local's references are climbed once more. A void member (`NextBytes`, `Shuffle`, the span
//    `GetItems` and `GetHexString`) is judged by the buffer it fills, then (one hop) that buffer's references;
// 2. an enclosing method, property or local function, out of lambdas (the generator loops 1 cannot follow).
// Test files are skipped (D8). Finding on the call; the detail names the name.
internal static class PredictableRandomPattern
{
    private const string RandomType = "System.Random";

    private const string StringType = "System.String";

    private const string ConvertType = "System.Convert";

    private const string ToStringMethod = "ToString";

    private static readonly HashSet<string> StringJoins = new(StringComparer.Ordinal) { "Concat", "Join" };

    private static readonly HashSet<string> ConvertEncoders = new(StringComparer.Ordinal) { "ToBase64String", "ToHexString", "ToHexStringLower" };

    // The parameter a void `Random` member fills: `NextBytes(buffer)`, `GetItems(choices, destination)`,
    // `GetHexString(destination)`, `Shuffle(values)`.
    private static readonly HashSet<string> BufferParameters = new(StringComparer.Ordinal) { "buffer", "destination", "values" };

    private static readonly HashSet<SyntaxKind> Arithmetic =
    [
        SyntaxKind.AddExpression, SyntaxKind.SubtractExpression, SyntaxKind.MultiplyExpression, SyntaxKind.ModuloExpression,
    ];

    public static void Apply(WalkContext ctx, string id)
    {
        if (ctx.IsTestFile)
        {
            return;
        }

        foreach (var invocation in ctx.Nodes(SyntaxKind.InvocationExpression).OfType<InvocationExpressionSyntax>())
        {
            if (ctx.Model.GetSymbolInfo(invocation).Symbol is IMethodSymbol method
                && Symbols.Is(method.ContainingType, RandomType)
                && Detail(ctx, invocation, method) is { } detail)
            {
                ctx.Report(id, invocation, detail);
            }
        }
    }

    private static string? Detail(WalkContext ctx, InvocationExpressionSyntax call, IMethodSymbol method)
    {
        var slot = method.ReturnsVoid ? BufferDetail(ctx, call) : ValueDetail(ctx, call);
        return slot ?? MemberDetail(call);
    }

    private static string? ValueDetail(WalkContext ctx, ExpressionSyntax value)
    {
        var landing = Landing(ctx.Model, value);
        return SlotDetail(ctx.Model, landing) ?? (AssignedLocal(ctx.Model, landing) is { } local ? HopDetail(ctx, local) : null);
    }

    private static string? BufferDetail(WalkContext ctx, InvocationExpressionSyntax call)
    {
        if (ctx.Model.GetOperation(call) is not IInvocationOperation operation
            || operation.Arguments.FirstOrDefault(argument => argument.Parameter is { } parameter && BufferParameters.Contains(parameter.Name))?.Syntax
                is not ArgumentSyntax buffer)
        {
            return null;
        }

        var symbol = ctx.Model.GetSymbolInfo(FixedBytes.Underlying(buffer.Expression)).Symbol;
        if (symbol is ILocalSymbol or IFieldSymbol or IPropertySymbol or IParameterSymbol && SecretNames.IsUnguessable(symbol.Name))
        {
            return $"The call fills `{symbol.Name}`.";
        }

        return symbol is ILocalSymbol local ? HopDetail(ctx, local) : null;
    }

    // One hop: the first reference to the local whose value lands under a security name.
    private static string? HopDetail(WalkContext ctx, ILocalSymbol local) =>
        ctx.Tree.GetRoot().DescendantNodes()
            .OfType<IdentifierNameSyntax>()
            .Where(name => name.Identifier.ValueText == local.Name && SymbolEqualityComparer.Default.Equals(ctx.Model.GetSymbolInfo(name).Symbol, local))
            .Select(name => SlotDetail(ctx.Model, Landing(ctx.Model, name)))
            .FirstOrDefault(detail => detail is not null);

    private static string? SlotDetail(SemanticModel model, ExpressionSyntax landing)
    {
        var (name, _) = SecretSlots.NameOf(model, landing);
        if (name is null || !SecretNames.IsUnguessable(name))
        {
            return null;
        }

        return SecretSlots.Outer(landing).Parent is ArrowExpressionClauseSyntax or ReturnStatementSyntax
            ? $"The value is returned by `{name}`."
            : $"The value is stored as `{name}`.";
    }

    private static string? MemberDetail(SyntaxNode call)
    {
        foreach (var ancestor in call.Ancestors())
        {
            var name = ancestor switch
            {
                MethodDeclarationSyntax method => method.Identifier.ValueText,
                PropertyDeclarationSyntax property => property.Identifier.ValueText,
                LocalFunctionStatementSyntax function => function.Identifier.ValueText,
                _ => null,
            };
            if (name is not null && SecretNames.IsUnguessable(name))
            {
                return $"The call is inside `{name}`.";
            }
        }

        return null;
    }

    // The local the value is declared or assigned as.
    private static ILocalSymbol? AssignedLocal(SemanticModel model, ExpressionSyntax landing)
    {
        var node = SecretSlots.Outer(landing);
        return node.Parent switch
        {
            EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax declarator } => model.GetDeclaredSymbol(declarator) as ILocalSymbol,
            AssignmentExpressionSyntax assignment when assignment.Right == node => model.GetSymbolInfo(assignment.Left).Symbol as ILocalSymbol,
            _ => null,
        };
    }

    // Where the value lands: climbed through the expressions that carry it on unchanged in kind.
    private static ExpressionSyntax Landing(SemanticModel model, ExpressionSyntax value)
    {
        while (Carrier(model, value) is { } outer)
        {
            value = outer;
        }

        return value;
    }

    private static ExpressionSyntax? Carrier(SemanticModel model, ExpressionSyntax value) =>
        value.Parent switch
        {
            ParenthesizedExpressionSyntax parenthesized => parenthesized,
            CastExpressionSyntax cast => cast,
            BinaryExpressionSyntax binary when Arithmetic.Contains(binary.Kind()) => binary,
            MemberAccessExpressionSyntax { Name.Identifier.ValueText: ToStringMethod, Parent: InvocationExpressionSyntax call } member
                when member.Expression == value => call,
            InterpolationSyntax { Parent: InterpolatedStringExpressionSyntax text } => text,
            ArgumentSyntax { Parent: ArgumentListSyntax { Parent: ExpressionSyntax call } } when IsTextBuilder(model, call) => call,
            _ => null,
        };

    // `string.Concat`, `string.Join`, `new string(...)`, or `Convert.ToBase64String`/`ToHexString`/`ToHexStringLower`.
    private static bool IsTextBuilder(SemanticModel model, ExpressionSyntax call)
    {
        if (model.GetSymbolInfo(call).Symbol is not IMethodSymbol method)
        {
            return false;
        }

        var type = Symbols.QualifiedName(method.ContainingType);
        return method.MethodKind == MethodKind.Constructor
            ? type == StringType
            : (type == StringType && StringJoins.Contains(method.Name)) || (type == ConvertType && ConvertEncoders.Contains(method.Name));
    }
}
