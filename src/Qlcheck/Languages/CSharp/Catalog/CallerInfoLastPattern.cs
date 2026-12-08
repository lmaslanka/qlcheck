// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// caller-info-last (plan 22): a caller-info parameter followed by one without caller info, `params` included (D3),
// in a method, constructor, operator, local function, delegate or indexer. Overrides and interface implementations
// are skipped: the base fixes the order, and the Finding is on the base (D3). Generated files are skipped (D15).
// Finding on the first caller-info parameter outside the trailing run.
internal static class CallerInfoLastPattern
{
    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        foreach (var node in ctx.Nodes(SyntaxKind.ParameterList).Concat(ctx.Nodes(SyntaxKind.BracketedParameterList)))
        {
            var list = (BaseParameterListSyntax)node;
            if (Judged(ctx, list.Parent) && FirstOutOfPlace(ctx, list.Parameters) is { } parameter)
            {
                ctx.Report(id, parameter);
            }
        }
    }

    // A declaration whose parameter order is its own to choose.
    private static bool Judged(WalkContext ctx, SyntaxNode? declaration) =>
        declaration switch
        {
            DelegateDeclarationSyntax => true,
            LocalFunctionStatementSyntax => true,
            BaseMethodDeclarationSyntax or IndexerDeclarationSyntax => ctx.Model.GetDeclaredSymbol(declaration) is { IsOverride: false } member
                && !Symbols.ImplementsInterface(member),
            _ => false,
        };

    private static ParameterSyntax? FirstOutOfPlace(WalkContext ctx, SeparatedSyntaxList<ParameterSyntax> parameters)
    {
        var hasCallerInfo = parameters.Select(parameter => ctx.Model.GetDeclaredSymbol(parameter) is { } symbol && CallerInfo.Has(symbol)).ToList();
        var lastPlain = hasCallerInfo.LastIndexOf(false);
        var first = hasCallerInfo.IndexOf(true);
        return first >= 0 && first < lastPlain ? parameters[first] : null;
    }
}
