// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Qlcheck.Languages.CSharp.Catalog;

// argument-order (plan 28, D1, D2): a positional argument (`ArgumentKind.Explicit`, so not a `params` element) that is
// an identifier `n`, not the name of its own parameter, while another parameter of the same method or constructor is
// named exactly `n` and `n` converts implicitly to that parameter's type, so the swap would compile. Parameters come
// from the argument operation, so reduced extension calls and constructor initializers line up. Recursive calls are
// not exempt. Generated files are skipped. Finding on the argument.
internal static class ArgumentOrderPattern
{
    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        foreach (var node in ctx.Nodes(SyntaxKind.Argument))
        {
            var argument = (ArgumentSyntax)node;
            if (argument is { NameColon: null, Expression: IdentifierNameSyntax name }
                && ctx.Model.GetOperation(argument) is IArgumentOperation { ArgumentKind: ArgumentKind.Explicit, Parameter: { ContainingSymbol: IMethodSymbol method } own }
                && Meant(ctx.Model, name, own, method) is { } meant)
            {
                var target = method.MethodKind == MethodKind.Constructor ? method.ContainingType.Name : method.Name;
                ctx.Report(id, argument, $"`{meant.Name}` is passed as `{own.Name}`; `{target}` has a parameter named `{meant.Name}`.");
            }
        }
    }

    // Another parameter named exactly like the argument, when the argument would convert to it.
    private static IParameterSymbol? Meant(SemanticModel model, IdentifierNameSyntax name, IParameterSymbol own, IMethodSymbol method) =>
        name.Identifier.ValueText != own.Name
        && method.Parameters.FirstOrDefault(other => other.Name == name.Identifier.ValueText) is { } meant
        && Converts(model, name, meant.Type)
            ? meant
            : null;

    private static bool Converts(SemanticModel model, ExpressionSyntax argument, ITypeSymbol parameter) =>
        model.GetTypeInfo(argument).Type is { } type && model.Compilation.ClassifyConversion(type, parameter).IsImplicit;
}
