// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// The `[Flags]` enum rows (plan 23); all skip generated files.
// - flags-initialized (Syntax): a member without a value after the first, which gets the previous value plus one
//   instead of a new bit; the first one is 0, a correct `None` (D2).
// - flags-none (Symbol): zero members, none of them named `None`; the first is reported.
internal static class FlagsPatterns
{
    private const string FlagsName = "Flags";

    private const string NoneName = "None";

    public static void Initialized(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        foreach (var node in ctx.Nodes(SyntaxKind.EnumDeclaration))
        {
            if (!Shapes.HasAttribute(node, FlagsName))
            {
                continue;
            }

            foreach (var member in ((EnumDeclarationSyntax)node).Members.Skip(1).Where(member => member.EqualsValue is null))
            {
                ctx.Report(id, member.Identifier);
            }
        }
    }

    public static void None(WalkContext ctx, string id)
    {
        foreach (var (_, members) in FlagsEnumsIn(ctx))
        {
            var zeros = members.Where(member => FlagsEnums.Bits(member.Symbol) == 0).ToList();
            if (zeros.Count > 0 && !zeros.Exists(zero => zero.Symbol.Name == NoneName))
            {
                ctx.Report(id, zeros[0].Syntax.Identifier);
            }
        }
    }

    // The `[Flags]` enums declared in the file, by symbol, with their members in declaration order.
    private static IEnumerable<(INamedTypeSymbol Type, List<(EnumMemberDeclarationSyntax Syntax, IFieldSymbol Symbol)> Members)> FlagsEnumsIn(WalkContext ctx)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            yield break;
        }

        foreach (var node in ctx.Nodes(SyntaxKind.EnumDeclaration))
        {
            if (ctx.Model.GetDeclaredSymbol(node) is INamedTypeSymbol type && FlagsEnums.IsFlags(type))
            {
                yield return (type, Members(ctx, (EnumDeclarationSyntax)node));
            }
        }
    }

    private static List<(EnumMemberDeclarationSyntax Syntax, IFieldSymbol Symbol)> Members(WalkContext ctx, EnumDeclarationSyntax declaration)
    {
        var members = new List<(EnumMemberDeclarationSyntax Syntax, IFieldSymbol Symbol)>();
        foreach (var member in declaration.Members)
        {
            if (ctx.Model.GetDeclaredSymbol(member) is { } symbol)
            {
                members.Add((member, symbol));
            }
        }

        return members;
    }
}
