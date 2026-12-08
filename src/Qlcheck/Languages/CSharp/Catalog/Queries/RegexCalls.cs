// Copyright (c) qlcheck contributors.
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// Regular expressions passed to calls (plan 24a, D16): an argument bound to a parameter marked
// `[StringSyntax(StringSyntaxAttribute.Regex)]`, which the BCL puts on every `Regex` API and
// `[RegularExpression]`, with the options from the parameter the attribute names. Calls, object creations and
// attributes alike.
internal static class RegexCalls
{
    private const string StringSyntaxType = "System.Diagnostics.CodeAnalysis.StringSyntaxAttribute";

    private const string RegexSyntax = "Regex";

    private const string OptionsName = "options";

    private const string MatchTimeoutName = "matchTimeout";

    private const string TimeoutMillisecondsName = "matchTimeoutMilliseconds";

    private const string GeneratedRegexType = "System.Text.RegularExpressions.GeneratedRegexAttribute";

    // How many locals and fields a receiver is followed through.
    private const int TraceDepth = 4;

    private static readonly SyntaxKind[] CallKinds =
    [
        SyntaxKind.InvocationExpression, SyntaxKind.ObjectCreationExpression, SyntaxKind.ImplicitObjectCreationExpression,
        SyntaxKind.Attribute,
    ];

    // Every call in the file with its target and arguments.
    public static IEnumerable<(IMethodSymbol Target, IReadOnlyList<IArgumentOperation> Arguments)> Calls(WalkContext ctx)
    {
        foreach (var node in CallKinds.SelectMany(ctx.Nodes))
        {
            if (Call(ctx.Model.GetOperation(node)) is { } call)
            {
                yield return call;
            }
        }
    }

    // The constant patterns of one call; a pattern whose options argument is not constant is left out.
    public static IEnumerable<RegexPattern> Constants(IReadOnlyList<IArgumentOperation> arguments)
    {
        foreach (var argument in arguments)
        {
            if (argument is { ArgumentKind: not ArgumentKind.DefaultValue, Parameter: { } parameter, Value.ConstantValue: { HasValue: true, Value: string pattern } }
                && OptionsParameter(parameter) is { } optionsName
                && Options(arguments, optionsName) is { } options)
            {
                yield return new RegexPattern(argument, pattern, options);
            }
        }
    }

    private static (IMethodSymbol Target, IReadOnlyList<IArgumentOperation> Arguments)? Call(IOperation? operation) =>
        operation switch
        {
            IInvocationOperation invocation => (invocation.TargetMethod, invocation.Arguments),
            IObjectCreationOperation { Constructor: { } constructor } creation => (constructor, creation.Arguments),
            IAttributeOperation { Operation: IObjectCreationOperation { Constructor: { } constructor } creation } => (constructor, creation.Arguments),
            _ => null,
        };

    // A `Regex` call with no bound on its work (D14): a static call without a `matchTimeout` and with constant options
    // that leave out `NonBacktracking`; an instance call whose receiver is traced, through locals that are not written
    // again and read-only fields, to such a `new Regex(...)` or to a `[GeneratedRegex]` member without a timeout. An
    // untraceable receiver (a parameter, an injected `Regex`) is bounded as far as anyone knows.
    // The call is read again as bound, since a control-flow graph's operations spill receivers into captures.
    public static bool IsUnbounded(SemanticModel model, IInvocationOperation call)
    {
        var bound = model.GetOperation(call.Syntax) as IInvocationOperation ?? call;
        return bound.Instance is null
            ? IsUnbounded(bound.TargetMethod, bound.Arguments)
            : IsUnboundedReceiver(model, bound.Instance, bound.Syntax, TraceDepth);
    }

    private static bool IsUnbounded(IMethodSymbol method, IReadOnlyList<IArgumentOperation> arguments) =>
        !method.Parameters.Any(parameter => parameter.Name == MatchTimeoutName)
        && Options(arguments, OptionsName) is { } options
        && !options.HasFlag(RegexOptions.NonBacktracking);

    private static bool IsUnboundedReceiver(SemanticModel model, IOperation receiver, SyntaxNode use, int depth)
    {
        if (depth == 0)
        {
            return false;
        }

        return Unwrapped(receiver) switch
        {
            IObjectCreationOperation { Constructor: { } constructor } creation => IsUnbounded(constructor, creation.Arguments),
            ILocalReferenceOperation { Local: var local } => Initializer(model, local) is { } value
                && !LocalFacts.WrittenBetween(model, local, value.Declarator, use)
                && IsUnboundedReceiver(model, value.Operation, use, depth - 1),
            IFieldReferenceOperation { Field: { IsReadOnly: true } field } => Initializer(model, field) is { } value
                && IsUnboundedReceiver(model, value.Operation, use, depth - 1),
            IInvocationOperation { Instance: null, TargetMethod: var method } => IsUnboundedGenerated(method),
            IPropertyReferenceOperation { Instance: null, Property: var property } => IsUnboundedGenerated(property),
            _ => false,
        };
    }

    // A `[GeneratedRegex]` member whose attribute gives no timeout and leaves out `NonBacktracking`.
    private static bool IsUnboundedGenerated(ISymbol member) =>
        member.GetAttributes().FirstOrDefault(attribute => attribute.AttributeClass is { } type && Symbols.QualifiedName(type) == GeneratedRegexType) is { AttributeConstructor: { } constructor } generated
        && !constructor.Parameters.Any(parameter => parameter.Name == TimeoutMillisecondsName)
        && !(generated.ConstructorArguments is [_, { Value: int options }, ..] && ((RegexOptions)options).HasFlag(RegexOptions.NonBacktracking));

    // The declarator and initializer of a local or field declared with one.
    private static (VariableDeclaratorSyntax Declarator, IOperation Operation)? Initializer(SemanticModel model, ISymbol symbol)
    {
        if (symbol.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() is not VariableDeclaratorSyntax { Initializer.Value: var value } declarator
            || !model.Compilation.ContainsSyntaxTree(value.SyntaxTree))
        {
            return null;
        }

        var operation = model.Compilation.GetSemanticModel(value.SyntaxTree).GetOperation(value);
        return operation is null ? null : (declarator, operation);
    }

    private static IOperation Unwrapped(IOperation operation) =>
        operation is IConversionOperation conversion ? Unwrapped(conversion.Operand) : operation;

    // The name of the options parameter a `[StringSyntax(Regex)]` parameter names ("" for none), or null when the
    // parameter is not marked.
    private static string? OptionsParameter(IParameterSymbol parameter)
    {
        var marking = parameter.GetAttributes().FirstOrDefault(attribute =>
            attribute.AttributeClass is { } type
            && Symbols.QualifiedName(type) == StringSyntaxType
            && attribute.ConstructorArguments is [{ Value: RegexSyntax }, ..]);
        if (marking is null)
        {
            return null;
        }

        return marking.ConstructorArguments is [_, { Kind: TypedConstantKind.Array, Values: [{ Value: string name }, ..] }] ? name : string.Empty;
    }

    private static RegexOptions? Options(IReadOnlyList<IArgumentOperation> arguments, string name)
    {
        var argument = name.Length == 0 ? null : arguments.FirstOrDefault(candidate => candidate.Parameter?.Name == name);
        return argument switch
        {
            null => RegexOptions.None,
            { Value.ConstantValue: { HasValue: true, Value: int value } } => (RegexOptions)value,
            _ => null,
        };
    }
}
