// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Qlcheck.Languages.CSharp.Catalog;

// parameter-name-matches-base (plan 28, CA1725, D15): a method or indexer parameter named differently (ordinal) from
// the parameter at the same position in its base declaration: the overridden member, the interface member it
// implements (explicitly or implicitly), or its partial definition. Base declarations from metadata count. Skipped:
// a name of underscores only, and a member whose base declarations disagree with each other. Generated files are
// skipped. Finding on the parameter; the detail gives the base name. No replacement: uses in the body would break.
internal static class BaseParameterNamePattern
{
    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        foreach (var node in ctx.Nodes(SyntaxKind.MethodDeclaration).Concat(ctx.Nodes(SyntaxKind.IndexerDeclaration)))
        {
            var parameters = node is MethodDeclarationSyntax method ? method.ParameterList.Parameters : ((IndexerDeclarationSyntax)node).ParameterList.Parameters;
            if (ctx.Model.GetDeclaredSymbol(node) is not { } symbol || BaseNames(symbol) is not { } names)
            {
                continue;
            }

            for (var index = 0; index < parameters.Count && index < names.Count; index++)
            {
                var name = parameters[index].Identifier.ValueText;
                if (name != names[index] && name.Trim('_').Length > 0)
                {
                    ctx.Report(id, parameters[index], $"The base declaration names it `{names[index]}`.");
                }
            }
        }
    }

    // The parameter names every base declaration agrees on, or null when there is none or they disagree.
    private static List<string>? BaseNames(ISymbol member)
    {
        var lists = Bases(member)
            .Select(Parameters)
            .Select(parameters => parameters.Select(parameter => parameter.Name).ToList())
            .ToList();
        return lists.Count > 0 && lists.TrueForAll(list => list.SequenceEqual(lists[0], StringComparer.Ordinal)) ? lists[0] : null;
    }

    private static IEnumerable<ISymbol> Bases(ISymbol member)
    {
        var (overridden, explicitBases, partial) = member switch
        {
            IMethodSymbol method => ((ISymbol?)method.OverriddenMethod, method.ExplicitInterfaceImplementations.Cast<ISymbol>(), (ISymbol?)method.PartialDefinitionPart),
            IPropertySymbol property => (property.OverriddenProperty, property.ExplicitInterfaceImplementations.Cast<ISymbol>(), null),
            _ => (null, [], null),
        };
        var implicitBases = member.ContainingType.AllInterfaces
            .SelectMany(face => face.GetMembers(member.Name))
            .Where(candidate => SymbolEqualityComparer.Default.Equals(member.ContainingType.FindImplementationForInterfaceMember(candidate), member));
        return explicitBases.Concat(implicitBases).Append(overridden).Append(partial).OfType<ISymbol>();
    }

    private static IReadOnlyList<IParameterSymbol> Parameters(ISymbol member) =>
        member switch
        {
            IMethodSymbol method => method.Parameters,
            IPropertySymbol property => property.Parameters,
            _ => [],
        };
}
