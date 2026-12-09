// Copyright (c) qlcheck contributors.
#:project ../src/Qlcheck/Qlcheck.csproj

// Builds `src/Qlcheck/Languages/CSharp/Catalog/framework-apis.tsv` (plan 40, D1, D2 and D9): one line per public or
// protected member of the newest .NET reference pack that netstandard2.0 lacks, with the first .NET (Core), .NET
// Standard and .NET Framework version whose pack has it (`-` for none). A member gets a line only when its versions
// differ from its type's, a nested type only when they differ from its outer type's. Ids are `FrameworkApis.IdOf`'s,
// the form qlcheck looks them up in. Run by hand from the repository root when the SDK major changes:
// `dotnet run tools/FrameworkApis.cs`. The packs are `<PackageDownload>` items in `tools/Directory.Build.targets`, which
// that command restores into the NuGet cache (network needed once); qlcheck itself never reads them.
using System.Globalization;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Qlcheck.Languages.CSharp;
using Qlcheck.Languages.CSharp.Catalog.Queries;

const string Output = "src/Qlcheck/Languages/CSharp/Catalog/framework-apis.tsv";
const string None = "-";
const string FrameworkPackVersion = "1.0.3";
const string CoreRefPackage = "Microsoft.NETCore.App.Ref";
const string CorePackage = "Microsoft.NETCore.App";

// Each pack: its moniker (the framework it stands for), its package and version, and the folders of its assemblies.
(string Moniker, string Package, string PackageVersion, string[] Folders)[] packs =
[
    ("netstandard2.0", "NETStandard.Library", "2.0.3", ["build/netstandard2.0/ref"]),
    ("netstandard2.1", "NETStandard.Library.Ref", "2.1.0", ["ref/netstandard2.1"]),
    ("netcoreapp2.0", CorePackage, "2.0.0", ["ref/netcoreapp2.0"]),
    ("netcoreapp2.1", CorePackage, "2.1.0", ["ref/netcoreapp2.1"]),
    ("netcoreapp3.0", CoreRefPackage, "3.0.0", ["ref/netcoreapp3.0"]),
    ("netcoreapp3.1", CoreRefPackage, "3.1.0", ["ref/netcoreapp3.1"]),
    ("net5.0", CoreRefPackage, "5.0.0", ["ref/net5.0"]),
    ("net6.0", CoreRefPackage, "6.0.0", ["ref/net6.0"]),
    ("net7.0", CoreRefPackage, "7.0.0", ["ref/net7.0"]),
    ("net8.0", CoreRefPackage, "8.0.22", ["ref/net8.0"]),
    ("net9.0", CoreRefPackage, "9.0.11", ["ref/net9.0"]),
    ("net10.0", CoreRefPackage, "10.0.0", ["ref/net10.0"]),
    ("net462", "Microsoft.NETFramework.ReferenceAssemblies.net462", FrameworkPackVersion, ["build/.NETFramework/v4.6.2", "build/.NETFramework/v4.6.2/Facades"]),
    ("net47", "Microsoft.NETFramework.ReferenceAssemblies.net47", FrameworkPackVersion, ["build/.NETFramework/v4.7", "build/.NETFramework/v4.7/Facades"]),
    ("net471", "Microsoft.NETFramework.ReferenceAssemblies.net471", FrameworkPackVersion, ["build/.NETFramework/v4.7.1", "build/.NETFramework/v4.7.1/Facades"]),
    ("net472", "Microsoft.NETFramework.ReferenceAssemblies.net472", FrameworkPackVersion, ["build/.NETFramework/v4.7.2", "build/.NETFramework/v4.7.2/Facades"]),
    ("net48", "Microsoft.NETFramework.ReferenceAssemblies.net48", FrameworkPackVersion, ["build/.NETFramework/v4.8", "build/.NETFramework/v4.8/Facades"]),
    ("net481", "Microsoft.NETFramework.ReferenceAssemblies.net481", FrameworkPackVersion, ["build/.NETFramework/v4.8.1", "build/.NETFramework/v4.8.1/Facades"]),
];

var root = Environment.GetEnvironmentVariable("NUGET_PACKAGES")
    ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages");

// Per pack, oldest first within each family: its framework, its ids, and each id's containing type.
var read = packs
    .Select(pack => (
        Framework: TargetFramework.Parse(pack.Moniker) ?? throw new InvalidOperationException($"unknown moniker {pack.Moniker}"),
        Apis: ReadPack(pack.Folders.Select(folder => Path.Combine(root, pack.Package.ToLowerInvariant(), pack.PackageVersion, folder)))))
    .ToList();
var baseline = read[0].Apis.Ids;
var newest = read.Last(pack => pack.Framework.Family == FrameworkFamily.NetCore).Apis;

var versions = newest.Ids
    .Where(id => !baseline.Contains(id))
    .ToDictionary(id => id, id => string.Join('\t', First(FrameworkFamily.NetCore, id), First(FrameworkFamily.NetStandard, id), First(FrameworkFamily.NetFramework, id)), StringComparer.Ordinal);
var lines = versions
    .Where(entry => newest.Parents.GetValueOrDefault(entry.Key) is not { } parent || versions.GetValueOrDefault(parent) != entry.Value)
    .Select(entry => $"{entry.Key}\t{entry.Value}")
    .Order(StringComparer.Ordinal)
    .ToList();

var text = new StringBuilder()
    .Append("# built from: ").AppendJoin(", ", packs.Select(pack => $"{pack.Moniker} ({pack.Package} {pack.PackageVersion})")).Append('\n')
    .Append("# id\tfirst .NET (Core)\tfirst .NET Standard\tfirst .NET Framework; an id not listed is in netstandard2.0 or not a platform member\n")
    .AppendJoin('\n', lines)
    .Append('\n');
File.WriteAllText(Output, text.ToString());
Console.WriteLine($"{Output}: {versions.Count.ToString(CultureInfo.InvariantCulture)} members newer than netstandard2.0, {lines.Count.ToString(CultureInfo.InvariantCulture)} lines");

// The first pack of the family, oldest first, that has the id.
string First(FrameworkFamily family, string id) =>
    read.Where(pack => pack.Framework.Family == family && pack.Apis.Ids.Contains(id)).Select(pack => pack.Framework.Version.ToString()).FirstOrDefault() ?? None;

// The ids of a pack's public and protected types and members, and each one's containing type.
static (HashSet<string> Ids, Dictionary<string, string> Parents) ReadPack(IEnumerable<string> folders)
{
    var references = folders
        .Where(Directory.Exists)
        .SelectMany(folder => Directory.GetFiles(folder, "*.dll"))
        .Select(file => (MetadataReference)MetadataReference.CreateFromFile(file))
        .ToList();
    if (references.Count == 0)
    {
        throw new InvalidOperationException($"no assemblies in {string.Join(", ", folders)}: is the pack in tools/Directory.Build.targets?");
    }

    var compilation = CSharpCompilation.Create("pack", references: references);
    var ids = new HashSet<string>(StringComparer.Ordinal);
    var parents = new Dictionary<string, string>(StringComparer.Ordinal);
    var spaces = new Stack<INamespaceSymbol>(references.Select(compilation.GetAssemblyOrModuleSymbol).OfType<IAssemblySymbol>().Select(assembly => assembly.GlobalNamespace));
    var types = new Stack<(INamedTypeSymbol Type, string? Outer)>();
    while (spaces.TryPop(out var space))
    {
        foreach (var inner in space.GetNamespaceMembers())
        {
            spaces.Push(inner);
        }

        foreach (var type in space.GetTypeMembers().Where(IsVisible))
        {
            types.Push((type, null));
        }
    }

    while (types.TryPop(out var entry))
    {
        if (FrameworkApis.IdOf(entry.Type) is not { } id)
        {
            continue;
        }

        ids.Add(id);
        if (entry.Outer is not null)
        {
            parents.TryAdd(id, entry.Outer);
        }

        foreach (var memberId in entry.Type.GetMembers().Where(IsListed).Select(FrameworkApis.IdOf).OfType<string>())
        {
            ids.Add(memberId);
            parents.TryAdd(memberId, id);
        }

        foreach (var nested in entry.Type.GetTypeMembers().Where(IsVisible))
        {
            types.Push((nested, id));
        }
    }

    return (ids, parents);
}

static bool IsVisible(ISymbol symbol) =>
    symbol.DeclaredAccessibility is Accessibility.Public or Accessibility.Protected or Accessibility.ProtectedOrInternal;

// Members other than nested types and accessors, which are reached through their property or event.
static bool IsListed(ISymbol member) =>
    IsVisible(member)
    && member is not INamedTypeSymbol
    && member is not IMethodSymbol { MethodKind: MethodKind.PropertyGet or MethodKind.PropertySet or MethodKind.EventAdd or MethodKind.EventRemove or MethodKind.EventRaise };
