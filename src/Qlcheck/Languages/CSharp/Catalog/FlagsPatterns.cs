// Copyright (c) qlcheck contributors.
using System.Globalization;
using System.Numerics;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// The `[Flags]` enum rows (plan 23); all skip generated files.
// - flags-initialized (Syntax): a member without a value after the first, which gets the previous value plus one
//   instead of a new bit; the first one is 0, a correct `None` (D2).
// - flags-none (Symbol): zero members, none of them named `None`; the first is reported.
// - flags-attribute-only-flags (Symbol): an initialized non-zero member using a bit no single-bit member defines, or
//   several bits written without naming a member (replacement: the OR of members). An all-ones value (D4) and every
//   member of an enum with a `...Mask` member (D5) are skipped.
internal static class FlagsPatterns
{
    private const string FlagsName = "Flags";

    private const string NoneName = "None";

    private const string MaskSuffix = "Mask";

    private const string HexPrefix = "0x";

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

    public static void OnlyFlags(WalkContext ctx, string id)
    {
        foreach (var (type, members) in FlagsEnumsIn(ctx))
        {
            if (members.Exists(member => member.Symbol.Name.EndsWith(MaskSuffix, StringComparison.Ordinal)))
            {
                continue;
            }

            var facts = new EnumFacts(type, members, FlagsEnums.Defined(type));
            foreach (var (syntax, symbol) in members)
            {
                var bits = FlagsEnums.Bits(symbol);
                if (syntax.EqualsValue is { Value: var value } && bits != 0 && bits != FlagsEnums.AllBits(type))
                {
                    ReportValue(ctx, id, facts, value, bits);
                }
            }
        }
    }

    // (a) a bit no single-bit member defines; else (b) several bits written without naming a member.
    private static void ReportValue(WalkContext ctx, string id, EnumFacts facts, ExpressionSyntax value, ulong bits)
    {
        var undefined = bits & ~facts.Defined;
        if (undefined != 0)
        {
            ctx.Report(id, value, UndefinedDetail(undefined));
            return;
        }

        if (BitOperations.PopCount(bits) > 1 && !NamesMember(ctx, value, facts.Type))
        {
            ctx.ReportWith(id, value, Combination(facts.Members, bits));
        }
    }

    private static string UndefinedDetail(ulong undefined)
    {
        var bits = new List<string>();
        var rest = undefined;
        while (rest != 0)
        {
            var lowest = rest & (~rest + 1);
            bits.Add(HexPrefix + lowest.ToString("X", CultureInfo.InvariantCulture));
            rest &= ~lowest;
        }

        var named = bits.Count == 1 ? $"bit {bits[0]}" : $"bits {string.Join(", ", bits[..^1])} and {bits[^1]}";
        return $"It uses {named}, which no single-bit member defines.";
    }

    private static bool NamesMember(WalkContext ctx, ExpressionSyntax value, INamedTypeSymbol type) =>
        value.DescendantNodesAndSelf()
            .OfType<IdentifierNameSyntax>()
            .Any(name => ctx.Model.GetSymbolInfo(name).Symbol is IFieldSymbol field && SymbolEqualityComparer.Default.Equals(field.ContainingType, type));

    // The single-bit members that make up the value, in declaration order; the first of two sharing a bit.
    private static string Combination(List<(EnumMemberDeclarationSyntax Syntax, IFieldSymbol Symbol)> members, ulong bits)
    {
        var names = new List<string>();
        var taken = 0UL;
        foreach (var (_, symbol) in members)
        {
            var bit = FlagsEnums.Bits(symbol);
            if (BitOperations.PopCount(bit) == 1 && (bits & bit) != 0 && (taken & bit) == 0)
            {
                names.Add(symbol.Name);
                taken |= bit;
            }
        }

        return string.Join(" | ", names);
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

    private sealed record EnumFacts(INamedTypeSymbol Type, List<(EnumMemberDeclarationSyntax Syntax, IFieldSymbol Symbol)> Members, ulong Defined);
}
