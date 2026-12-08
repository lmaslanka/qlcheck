// Copyright (c) qlcheck contributors.
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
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
