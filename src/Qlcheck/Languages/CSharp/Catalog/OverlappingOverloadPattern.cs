// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Qlcheck.Languages.CSharp.Catalog;

// no-overlapping-overload (plan 28, D18): a method or constructor `A` with optional parameters whose required
// parameters match, in count, type (`SymbolEqualityComparer.Default`), ref kind and type-parameter count, the whole
// parameter list of another member `B` of the same kind and name in the same type (all parts; inherited overloads are
// not looked at). A positional call without the optional arguments binds to `B`, so `A`'s defaults are reachable only
// through named arguments. `params` parameters are not optional. Generated files are skipped. Finding on `A`'s first
// optional parameter; the detail names `B`.
internal static class OverlappingOverloadPattern
{
    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        foreach (var node in ctx.Nodes(SyntaxKind.MethodDeclaration).Concat(ctx.Nodes(SyntaxKind.ConstructorDeclaration)))
        {
            var declaration = (BaseMethodDeclarationSyntax)node;
            if (ctx.Model.GetDeclaredSymbol(declaration) is not IMethodSymbol method
                || FirstOptional(method) is not { } first
                || Shadowing(method, first) is not { } other)
            {
                continue;
            }

            ctx.Report(id, declaration.ParameterList.Parameters[first], $"A call without them binds to `{Signature(other)}`.");
        }
    }

    private static int? FirstOptional(IMethodSymbol method)
    {
        for (var index = 0; index < method.Parameters.Length; index++)
        {
            if (method.Parameters[index].IsOptional)
            {
                return index;
            }
        }

        return null;
    }

    // The other overload whose parameters are exactly the first `required` parameters of the method.
    private static IMethodSymbol? Shadowing(IMethodSymbol method, int required) =>
        method.ContainingType.GetMembers(method.Name)
            .OfType<IMethodSymbol>()
            .FirstOrDefault(other => !SymbolEqualityComparer.Default.Equals(other, method)
                && other.MethodKind == method.MethodKind
                && other.Arity == method.Arity
                && other.Parameters.Length == required
                && other.Parameters.Zip(method.Parameters, Same).All(same => same));

    private static bool Same(IParameterSymbol left, IParameterSymbol right) =>
        left.RefKind == right.RefKind && SymbolEqualityComparer.Default.Equals(left.Type, right.Type);

    private static string Signature(IMethodSymbol method)
    {
        var name = method.MethodKind == MethodKind.Constructor ? method.ContainingType.Name : method.Name;
        var parameters = string.Join(", ", method.Parameters.Select(parameter => parameter.Type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)));
        return $"{name}({parameters})";
    }
}
