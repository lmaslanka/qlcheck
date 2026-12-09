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
// Neither rule applies when the value is a time or a comparison operand (plan 41 D2, D3): an argument of a `TimeSpan`,
// `DateTime`, `DateTimeOffset` or `TimeOnly` member, a slot with a time name (`millisecondsDelay`, a local `delay`), or
// an operand of `==`, `!=`, `<`, `<=`, `>` or `>=` (sampling, or a value checked and dropped).
// Test files are skipped (D8). Finding on the call; the detail names the name. The advice names only the
// `RandomNumberGenerator` members every target has (plan 40).
internal static class PredictableRandomPattern
{
    private const string RandomType = "System.Random";

    private const string StringType = "System.String";

    private const string ConvertType = "System.Convert";

    private const string ToStringMethod = "ToString";

    private const string Premise = "Do not use `System.Random` for a value that must not be guessed (a token, password, key, salt, nonce, session id or one-time code): its output follows from its seed and a few earlier values.";

    private const string MembersAdvice = " Use `RandomNumberGenerator`: ";

    private const string BaselineAdvice = " Use `RandomNumberGenerator.Create()` and `GetBytes`.";

    private const string GetInt32Api = "M:System.Security.Cryptography.RandomNumberGenerator.GetInt32(System.Int32)~System.Int32";

    private const string GetBytesApi = "M:System.Security.Cryptography.RandomNumberGenerator.GetBytes(System.Int32)~System.Byte[]";

    private const string GetHexStringApi = "M:System.Security.Cryptography.RandomNumberGenerator.GetHexString(System.Int32,System.Boolean)~System.String";

    private const string GetStringApi = "M:System.Security.Cryptography.RandomNumberGenerator.GetString(System.ReadOnlySpan{System.Char},System.Int32)~System.String";

    // The `RandomNumberGenerator` members the advice names, in its order, by the API each needs (plan 40, D5).
    private static readonly (string Name, string Api)[] Members =
    [
        ("GetInt32", GetInt32Api), ("GetBytes", GetBytesApi), ("GetHexString", GetHexStringApi), ("GetString", GetStringApi),
    ];

    private static readonly HashSet<string> StringJoins = new(StringComparer.Ordinal) { "Concat", "Join" };

    private static readonly HashSet<string> ConvertEncoders = new(StringComparer.Ordinal) { "ToBase64String", "ToHexString", "ToHexStringLower" };

    // The parameter a void `Random` member fills: `NextBytes(buffer)`, `GetItems(choices, destination)`,
    // `GetHexString(destination)`, `Shuffle(values)`.
    private static readonly HashSet<string> BufferParameters = new(StringComparer.Ordinal) { "buffer", "destination", "values" };

    private static readonly HashSet<string> TimeTypes = new(StringComparer.Ordinal)
    {
        "System.TimeSpan", "System.DateTime", "System.DateTimeOffset", "System.TimeOnly",
    };

    private static readonly HashSet<SyntaxKind> Comparisons =
    [
        SyntaxKind.EqualsExpression, SyntaxKind.NotEqualsExpression, SyntaxKind.LessThanExpression,
        SyntaxKind.LessThanOrEqualExpression, SyntaxKind.GreaterThanExpression, SyntaxKind.GreaterThanOrEqualExpression,
    ];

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

        var message = Message(ctx, id);
        foreach (var invocation in ctx.Nodes(SyntaxKind.InvocationExpression).OfType<InvocationExpressionSyntax>())
        {
            if (ctx.Model.GetSymbolInfo(invocation).Symbol is IMethodSymbol method
                && Symbols.Is(method.ContainingType, RandomType)
                && Detail(ctx, invocation, method) is { } detail)
            {
                ctx.ReportCustom(id, invocation, $"{message} {detail}");
            }
        }
    }

    // The message naming the members given (plan 40, D5): "`A`, `B` or `C`"; with none, `Create()` and `GetBytes`.
    // With every member it is the json message.
    internal static string Compose(IReadOnlyList<string> members)
    {
        if (members.Count == 0)
        {
            return Premise + BaselineAdvice;
        }

        var named = members.Select(member => $"`{member}`").ToList();
        var list = named.Count == 1 ? named[0] : $"{string.Join(", ", named[..^1])} or {named[^1]}";
        return $"{Premise}{MembersAdvice}{list}.";
    }

    // The json message where every target has every member; else the members every target has.
    private static string Message(WalkContext ctx, string id)
    {
        var allowed = Members.Where(member => TargetFrameworks.Allow(ctx, member.Api)).Select(member => member.Name).ToList();
        return allowed.Count == Members.Length ? ctx.Message(id) : Compose(allowed);
    }

    private static string? Detail(WalkContext ctx, InvocationExpressionSyntax call, IMethodSymbol method)
    {
        if (method.ReturnsVoid)
        {
            return BufferDetail(ctx, call) ?? MemberDetail(call);
        }

        var landing = Landing(ctx.Model, call);
        return IsTimeOrComparison(ctx.Model, landing) ? null : ValueDetail(ctx, landing) ?? MemberDetail(call);
    }

    private static string? ValueDetail(WalkContext ctx, ExpressionSyntax landing) =>
        SlotDetail(ctx.Model, landing) ?? (AssignedLocal(ctx.Model, landing) is { } local ? HopDetail(ctx, local) : null);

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
            .Select(name => Landing(ctx.Model, name))
            .Where(landing => !IsTimeOrComparison(ctx.Model, landing))
            .Select(landing => SlotDetail(ctx.Model, landing))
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

    // The value is a time, or checked and dropped (plan 41 D2, D3).
    private static bool IsTimeOrComparison(SemanticModel model, ExpressionSyntax landing)
    {
        var node = SecretSlots.Outer(landing);
        if (node.Parent is BinaryExpressionSyntax binary && Comparisons.Contains(binary.Kind()))
        {
            return true;
        }

        if (node.Parent is ArgumentSyntax { Parent: ArgumentListSyntax { Parent: ExpressionSyntax call } }
            && model.GetSymbolInfo(call).Symbol is IMethodSymbol callee
            && TimeTypes.Contains(Symbols.QualifiedName(callee.ContainingType)))
        {
            return true;
        }

        return SecretNames.IsTimeName(SecretSlots.NameOf(model, landing).Name);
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
