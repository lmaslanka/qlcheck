// Copyright (c) qlcheck contributors.
using System.Globalization;
using System.Text;
using Microsoft.CodeAnalysis;

namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// When each platform API appeared (plan 40, D1-D3), from `framework-apis.tsv`, which `tools/FrameworkApis.cs` builds
// from the reference packs: one line per member of the newest .NET pack that netstandard2.0 lacks, keyed by its
// documentation id, with the first .NET (Core), .NET Standard and .NET Framework version that has it. A member without
// a line of its own reads its type's, a nested type its outer type's. An id not in the index is baseline (in
// netstandard2.0, so in .NET Core 2.0 and .NET Framework 4.6.1) or not a platform member: it needs no gate.
// Compilations bind against the running .NET, so this is how a row asks whether an older target has an API.
internal static class FrameworkApis
{
    private const string ResourceName = "Qlcheck.Languages.CSharp.Catalog.framework-apis.tsv";

    private const string BuiltFrom = "# built from: ";

    private const string NoVersion = "-";

    private const char Comment = '#';

    private const char Column = '\t';

    private const char Nested = '.';

    private const string PackSeparator = ", ";

    private const string ZeroArity = "`0";

    private static readonly Lazy<Index> Loaded = new(Load);

    // The newest .NET whose pack the index read.
    public static Version NewestNet => Loaded.Value.NewestNet;

    // Null for a baseline member, a source or package member, or an id not in the index.
    public static ApiAvailability? Of(ISymbol symbol)
    {
        var definition = Definition(symbol);
        if (definition.Locations.Any(location => location.IsInSource))
        {
            return null;
        }

        for (var current = definition; current is not null; current = current.ContainingType)
        {
            if (IdOf(current) is { } id && Loaded.Value.Entries.TryGetValue(id, out var api))
            {
                return api;
            }
        }

        return null;
    }

    // By documentation id, as `IdOf` writes it: the member's line, else its type's, else its outer type's.
    public static ApiAvailability? Of(string documentationId)
    {
        for (var id = documentationId; id is not null; id = Outer(id))
        {
            if (Loaded.Value.Entries.TryGetValue(id, out var api))
            {
                return api;
            }
        }

        return null;
    }

    // Roslyn's declaration id, in the one form `Canonical` gives.
    public static string? IdOf(ISymbol symbol) =>
        DocumentationCommentId.CreateDeclarationId(symbol) is { } id ? Canonical(id) : null;

    // Roslyn writes a generic type named in its own members' signatures as `Span`1` (a nested type as
    // `Dictionary`2.Enumerator`0`) from metadata without nullable annotations, and as `Span{`0}` (`Dictionary{`0,`1}.Enumerator`)
    // from metadata with them; both become `Span`1` and `Dictionary`2.Enumerator`.
    public static string Canonical(string id)
    {
        var text = new StringBuilder(id.Length);
        for (var at = 0; at < id.Length; at++)
        {
            if (IsZeroArity(id, at))
            {
                at += ZeroArity.Length - 1;
            }
            else if (id[at] == '{' && OwnParameters(id, at) is var (count, end))
            {
                text.Append('`').Append(count.ToString(CultureInfo.InvariantCulture));
                at = end;
            }
            else
            {
                text.Append(id[at]);
            }
        }

        return text.ToString();
    }

    private static ISymbol Definition(ISymbol symbol) =>
        symbol switch
        {
            IMethodSymbol { AssociatedSymbol: { } owner } => owner.OriginalDefinition,
            IMethodSymbol { ReducedFrom: { } unreduced } => unreduced.OriginalDefinition,
            _ => symbol.OriginalDefinition,
        };

    // `` `0`` right after a name: the arity Roslyn writes for a non-generic type nested in a generic one.
    private static bool IsZeroArity(string id, int at)
    {
        var after = at + ZeroArity.Length;
        return at > 0 && (char.IsAsciiLetterOrDigit(id[at - 1]) || id[at - 1] == '_')
            && id.AsSpan(at).StartsWith(ZeroArity, StringComparison.Ordinal)
            && (after == id.Length || !char.IsAsciiDigit(id[after]));
    }

    // `{`0,`1,...}` at `open`: the count of type parameters and the index of `}`; null for any other argument list.
    private static (int Count, int End)? OwnParameters(string id, int open)
    {
        var end = id.IndexOf('}', open);
        if (end < 0)
        {
            return null;
        }

        var arguments = id[(open + 1)..end].Split(',');
        for (var index = 0; index < arguments.Length; index++)
        {
            if (arguments[index] != $"`{index.ToString(CultureInfo.InvariantCulture)}")
            {
                return null;
            }
        }

        return (arguments.Length, end);
    }

    // The id of the type that declares this one: `M:A.B.C(int)` to `T:A.B`; null past the outermost name.
    private static string? Outer(string id)
    {
        var name = id[(id.IndexOf(':', StringComparison.Ordinal) + 1)..];
        var cut = name.IndexOfAny(['(', '~']);
        var path = cut < 0 ? name : name[..cut];
        var last = path.LastIndexOf(Nested);
        return last < 0 ? null : $"T:{path[..last]}";
    }

    private static Index Load()
    {
        using var stream = typeof(FrameworkApis).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Embedded resource '{ResourceName}' not found.");
        using var reader = new StreamReader(stream);
        var entries = new Dictionary<string, ApiAvailability>(StringComparer.Ordinal);
        var newest = new Version(0, 0);
        for (var line = reader.ReadLine(); line is not null; line = reader.ReadLine())
        {
            if (line.StartsWith(BuiltFrom, StringComparison.Ordinal))
            {
                newest = NewestNetIn(line[BuiltFrom.Length..]);
                continue;
            }

            if (!line.StartsWith(Comment) && line.Split(Column) is [var id, var netCore, var netStandard, var netFramework])
            {
                entries[id] = new ApiAvailability(Version.Parse(netCore), VersionOf(netStandard), VersionOf(netFramework));
            }
        }

        return new Index(entries, newest);
    }

    // The newest .NET (Core) moniker in `net8.0 (Microsoft.NETCore.App.Ref 8.0.22), net10.0 (...)`.
    private static Version NewestNetIn(string packs) =>
        packs.Split(PackSeparator)
            .Select(pack => TargetFramework.Parse(pack.Split(' ')[0]))
            .OfType<TargetFramework>()
            .Where(framework => framework.Family == FrameworkFamily.NetCore)
            .Select(framework => framework.Version)
            .DefaultIfEmpty(new Version(0, 0))
            .Max()!;

    private static Version? VersionOf(string field) => field == NoVersion ? null : Version.Parse(field);

    private sealed record Index(Dictionary<string, ApiAvailability> Entries, Version NewestNet);
}
