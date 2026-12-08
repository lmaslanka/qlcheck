// Copyright (c) qlcheck contributors.
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Qlcheck.Languages.CSharp;

// The build settings a compilation needs, read in process from the csproj and the nearest
// Directory.Build.props (ADR 0011). Only unconditioned groups and elements count; the csproj wins
// over the props file, and within a file the last value wins.
internal sealed record ProjectSettings(
    string Sdk,
    NullableContextOptions Nullable,
    OutputKind OutputKind,
    IReadOnlyList<string> TargetFrameworks,
    bool ImplicitUsings,
    IReadOnlyList<ProjectUsing> Usings,
    IReadOnlyList<string> FrameworkReferences)
{
    private const string DirectoryBuildProps = "Directory.Build.props";

    private const string PropertyGroupName = "PropertyGroup";

    private const string ItemGroupName = "ItemGroup";

    private const string ConditionName = "Condition";

    private const string SdkName = "Sdk";

    private const string NameAttribute = "Name";

    private const string ImportName = "Import";

    private const string IncludeName = "Include";

    private const string RemoveName = "Remove";

    private const string AliasName = "Alias";

    private const string StaticName = "Static";

    private const string UsingName = "Using";

    private const string FrameworkReferenceName = "FrameworkReference";

    private const string NullableName = "Nullable";

    private const string AssemblyNameName = "AssemblyName";

    private const string OutputTypeName = "OutputType";

    private const string TargetFrameworkName = "TargetFramework";

    private const string TargetFrameworksName = "TargetFrameworks";

    private const string ImplicitUsingsName = "ImplicitUsings";

    private const string LangVersionName = "LangVersion";

    private const string DefineConstantsName = "DefineConstants";

    private const string DisableImplicitFrameworkDefinesName = "DisableImplicitFrameworkDefines";

    private const string InheritedDefines = "$(DefineConstants)";

    private const string TraceSymbol = "TRACE";

    private const string DebugSymbol = "DEBUG";

    private const string EnableValue = "enable";

    private const string TrueValue = "true";

    private const string ExeValue = "Exe";

    private const char ListSeparator = ';';

    private const char SdkVersionSeparator = '/';

    private const string NetPrefix = "net";

    private const string NetCoreAppPrefix = "netcoreapp";

    private const string NetStandardPrefix = "netstandard";

    private const int FirstAnnotatedNet = 5;

    // SDKs whose own props set <OutputType>Exe</OutputType> unconditionally, after Directory.Build.props is
    // imported: only the csproj can change it (plan 33).
    private static readonly string[] AppSdks =
    [
        "Microsoft.NET.Sdk.Web",
        "Microsoft.NET.Sdk.Worker",
        "Microsoft.NET.Sdk.BlazorWebAssembly",
    ];

    private const int FirstAnnotatedNetCoreApp = 3;

    // netX.0 defaults to C# 9 + (X - 5) (Microsoft.CSharp.Core.targets).
    private const int FirstNetMajor = 5;

    private const int FirstNetLanguage = 9;

    private static readonly LanguageVersion Latest = LanguageVersion.Latest.MapSpecifiedToEffectiveVersion();

    private static readonly Version NetStandardWithCSharp8 = Version.Parse("2.1");

    // Whether the framework's own APIs carry nullable annotations for at least one target. Without
    // them, nullable warnings bound against qlcheck's net10 references would not match the build.
    // A project with no target listed is taken to be annotated.
    public bool HasNullableAnnotatedTarget => TargetFrameworks.Count == 0 || TargetFrameworks.Any(IsAnnotated);

    // Every SDK the project names: each entry of Project/@Sdk, each <Sdk Name> and each <Import Sdk>, in
    // that order, without versions. Sdk is the first of them.
    public IReadOnlyList<string> Sdks { get; init; } = [];

    // The language version the project's files are parsed with: <LangVersion>, else the default of the
    // framework they are parsed for (ParseFramework), else the latest, as the effective version (plan 33).
    public LanguageVersion LanguageVersion { get; init; } = Latest;

    // The target framework the project's files are parsed for (plan 33, D1): the one with the newest default
    // language version, the first listed on a tie; null when no framework is read.
    public string? ParseFramework { get; init; }

    // The preprocessor symbols of a Debug build of ParseFramework (plan 33, D2): the DefineConstants the props
    // file and the csproj compose around the SDK's TRACE, then DEBUG and the framework symbols.
    public IReadOnlyList<string> PreprocessorSymbols { get; init; } = [];

    public CSharpParseOptions ParseOptions =>
        CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion).WithPreprocessorSymbols(PreprocessorSymbols);

    // The <AssemblyName> property, or null when the project keeps the default (the csproj file name).
    public string? AssemblyName { get; init; }

    // Every unconditioned property, by case-insensitive name, for settings read by name elsewhere
    // (the opt-in SDK generators, ADR 0015).
    public IReadOnlyDictionary<string, string> Properties { get; init; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    public static ProjectSettings Load(string csproj)
    {
        var project = XDocument.Load(csproj);
        var props = FindDirectoryBuildProps(csproj);
        XDocument[] documents = props is null ? [project] : [XDocument.Load(props), project];
        var properties = ReadProperties(documents);
        var sdks = SdksOf(project);
        var frameworks = TargetFrameworksOf(properties);
        var parseFramework = frameworks.Count == 0 ? null : frameworks.MaxBy(DefaultLanguageVersion);
        var outputType = sdks.Any(sdk => AppSdks.Contains(sdk, StringComparer.OrdinalIgnoreCase))
            ? ReadProperties([project]).GetValueOrDefault(OutputTypeName, ExeValue)
            : properties.GetValueOrDefault(OutputTypeName);
        return new ProjectSettings(
            sdks.FirstOrDefault() ?? string.Empty,
            NullableOf(properties.GetValueOrDefault(NullableName)),
            OutputKindOf(outputType),
            frameworks,
            IsOn(properties.GetValueOrDefault(ImplicitUsingsName)),
            Items(documents, UsingName).SelectMany(UsingsOf).ToList(),
            FrameworkReferencesOf(Items(documents, FrameworkReferenceName)))
        {
            Sdks = sdks,
            ParseFramework = parseFramework,
            LanguageVersion = LanguageVersionOf(properties.GetValueOrDefault(LangVersionName), parseFramework),
            PreprocessorSymbols = SymbolsOf(documents, IsOn(properties.GetValueOrDefault(DisableImplicitFrameworkDefinesName)) ? null : parseFramework),
            AssemblyName = properties.GetValueOrDefault(AssemblyNameName) is { Length: > 0 } name ? name : null,
            Properties = properties,
        };
    }

    private static string? FindDirectoryBuildProps(string csproj)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(csproj));
        while (!string.IsNullOrEmpty(dir))
        {
            var candidate = Path.Combine(dir, DirectoryBuildProps);
            if (File.Exists(candidate))
            {
                return candidate;
            }

            dir = Path.GetDirectoryName(dir);
        }

        return null;
    }

    private static Dictionary<string, string> ReadProperties(IEnumerable<XDocument> documents)
    {
        var properties = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var property in Unconditioned(documents, PropertyGroupName))
        {
            properties[property.Name.LocalName] = property.Value.Trim();
        }

        return properties;
    }

    private static IEnumerable<XElement> Items(IEnumerable<XDocument> documents, string itemName) =>
        Unconditioned(documents, ItemGroupName).Where(item => item.Name.LocalName == itemName);

    private static IEnumerable<XElement> Unconditioned(IEnumerable<XDocument> documents, string groupName) =>
        from document in documents
        from grp in TopLevel(document).Where(element => element.Name.LocalName == groupName)
        where !HasCondition(grp)
        from element in grp.Elements()
        where !HasCondition(element)
        select element;

    private static IEnumerable<XElement> TopLevel(XDocument document) =>
        document.Root?.Elements() ?? [];

    private static bool HasCondition(XElement element) =>
        !string.IsNullOrWhiteSpace(element.Attribute(ConditionName)?.Value);

    private static IReadOnlyList<string> SdksOf(XDocument project)
    {
        var listed = Split(project.Root?.Attribute(SdkName)?.Value);
        var elements = TopLevel(project)
            .Where(element => element.Name.LocalName == SdkName)
            .Select(element => element.Attribute(NameAttribute)?.Value);
        var imports = TopLevel(project)
            .Where(element => element.Name.LocalName == ImportName)
            .Select(element => element.Attribute(SdkName)?.Value);
        return listed.Concat(elements).Concat(imports)
            .OfType<string>()
            .Select(sdk => sdk.Split(SdkVersionSeparator)[0].Trim())
            .Where(sdk => sdk.Length > 0)
            .ToList();
    }

    private static NullableContextOptions NullableOf(string? value) =>
        value?.ToLowerInvariant() switch
        {
            "enable" => NullableContextOptions.Enable,
            "warnings" => NullableContextOptions.Warnings,
            "annotations" => NullableContextOptions.Annotations,
            _ => NullableContextOptions.Disable,
        };

    private static OutputKind OutputKindOf(string? value) =>
        value?.ToLowerInvariant() switch
        {
            "exe" => OutputKind.ConsoleApplication,
            "winexe" => OutputKind.WindowsApplication,
            _ => OutputKind.DynamicallyLinkedLibrary,
        };

    // net5.0 and later, and netcoreapp3.x; not netstandard*, net4x (`net48`) or netcoreapp1-2.
    private static bool IsAnnotated(string tfm)
    {
        var name = tfm.Split('-')[0].ToLowerInvariant();
        if (name.StartsWith(NetStandardPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        if (name.StartsWith(NetCoreAppPrefix, StringComparison.Ordinal))
        {
            return MajorOf(name[NetCoreAppPrefix.Length..]) >= FirstAnnotatedNetCoreApp;
        }

        if (name.StartsWith(NetPrefix, StringComparison.Ordinal) && name.Contains('.', StringComparison.Ordinal))
        {
            return MajorOf(name[NetPrefix.Length..]) >= FirstAnnotatedNet;
        }

        return !name.StartsWith(NetPrefix, StringComparison.Ordinal);
    }

    // As the SDK composes them: the props file's DefineConstants, then TRACE (Microsoft.NET.Sdk.CSharp.props),
    // then the csproj's, then the configuration and framework symbols (targets). A value without
    // $(DefineConstants) replaces the list; an entry that is no identifier (another property) is dropped.
    private static List<string> SymbolsOf(IReadOnlyList<XDocument> documents, string? framework)
    {
        var symbols = new List<string>();
        for (var i = 0; i < documents.Count; i++)
        {
            if (i == documents.Count - 1)
            {
                symbols.Add(TraceSymbol);
            }

            foreach (var define in Unconditioned([documents[i]], PropertyGroupName).Where(element => element.Name.LocalName == DefineConstantsName))
            {
                var entries = Split(define.Value).ToList();
                if (!entries.Contains(InheritedDefines, StringComparer.OrdinalIgnoreCase))
                {
                    symbols.Clear();
                }

                symbols.AddRange(entries.Where(entry => SyntaxFacts.IsValidIdentifier(entry)));
            }
        }

        symbols.Add(DebugSymbol);
        if (framework is not null)
        {
            symbols.AddRange(FrameworkSymbols.For(framework));
        }

        return symbols.Distinct(StringComparer.Ordinal).ToList();
    }

    // An unparsable <LangVersion> (`15` before Roslyn knows C# 15, a typo) gives the latest, as before.
    private static LanguageVersion LanguageVersionOf(string? langVersion, string? framework)
    {
        if (!string.IsNullOrEmpty(langVersion))
        {
            return LanguageVersionFacts.TryParse(langVersion, out var version) ? version.MapSpecifiedToEffectiveVersion() : Latest;
        }

        return framework is null ? Latest : DefaultLanguageVersion(framework);
    }

    // The SDK's default for a target framework; a platform suffix (`net8.0-windows`) changes nothing.
    private static LanguageVersion DefaultLanguageVersion(string tfm)
    {
        var name = tfm.Split('-')[0].ToLowerInvariant();
        if (name.StartsWith(NetCoreAppPrefix, StringComparison.Ordinal))
        {
            return MajorOf(name[NetCoreAppPrefix.Length..]) >= FirstAnnotatedNetCoreApp ? LanguageVersion.CSharp8 : LanguageVersion.CSharp7_3;
        }

        if (name.StartsWith(NetStandardPrefix, StringComparison.Ordinal))
        {
            return Version.TryParse(name[NetStandardPrefix.Length..], out var version) && version >= NetStandardWithCSharp8
                ? LanguageVersion.CSharp8
                : LanguageVersion.CSharp7_3;
        }

        if (name.StartsWith(NetPrefix, StringComparison.Ordinal) && name.Contains('.', StringComparison.Ordinal))
        {
            var major = MajorOf(name[NetPrefix.Length..]);
            if (major >= FirstNetMajor)
            {
                var number = (FirstNetLanguage + major - FirstNetMajor).ToString(System.Globalization.CultureInfo.InvariantCulture);
                return LanguageVersionFacts.TryParse(number, out var version) ? version : Latest;
            }
        }

        return LanguageVersion.CSharp7_3;
    }

    private static int MajorOf(string version) =>
        int.TryParse(version.Split('.')[0], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var major)
            ? major
            : 0;

    private static IReadOnlyList<string> TargetFrameworksOf(Dictionary<string, string> properties)
    {
        if (properties.TryGetValue(TargetFrameworkName, out var single) && single.Length > 0)
        {
            return [single];
        }

        return Split(properties.GetValueOrDefault(TargetFrameworksName)).ToList();
    }

    private static bool IsOn(string? value) =>
        string.Equals(value, EnableValue, StringComparison.OrdinalIgnoreCase)
        || string.Equals(value, TrueValue, StringComparison.OrdinalIgnoreCase);

    private static IEnumerable<ProjectUsing> UsingsOf(XElement item)
    {
        var alias = Metadata(item, AliasName);
        var isStatic = IsOn(Metadata(item, StaticName));
        foreach (var name in Split(item.Attribute(IncludeName)?.Value))
        {
            yield return new ProjectUsing(name, Remove: false, string.IsNullOrEmpty(alias) ? null : alias, isStatic);
        }

        foreach (var name in Split(item.Attribute(RemoveName)?.Value))
        {
            yield return new ProjectUsing(name, Remove: true, Alias: null, Static: false);
        }
    }

    private static IReadOnlyList<string> FrameworkReferencesOf(IEnumerable<XElement> items)
    {
        var references = new List<string>();
        foreach (var item in items)
        {
            references.AddRange(Split(item.Attribute(IncludeName)?.Value));
            var removed = Split(item.Attribute(RemoveName)?.Value).ToHashSet(StringComparer.OrdinalIgnoreCase);
            references.RemoveAll(removed.Contains);
        }

        return references;
    }

    // MSBuild item metadata may be written as an attribute or as a child element.
    private static string? Metadata(XElement item, string name) =>
        item.Attribute(name)?.Value.Trim()
        ?? item.Elements().FirstOrDefault(child => child.Name.LocalName == name)?.Value.Trim();

    private static IEnumerable<string> Split(string? list) =>
        (list ?? string.Empty)
            .Split(ListSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
