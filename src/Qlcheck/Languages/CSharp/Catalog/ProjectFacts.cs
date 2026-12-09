// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis.CSharp;

namespace Qlcheck.Languages.CSharp.Catalog;

// What a walk row may ask about the file's project (plans 24a, D4 and D17): its target frameworks and its build
// properties. Empty for a loose file.
internal sealed record ProjectFacts(IReadOnlyList<string> TargetFrameworks, IReadOnlyDictionary<string, string> Properties)
{
    private const string LangVersionName = "LangVersion";

    private static readonly LanguageVersion Latest = LanguageVersion.Latest.MapSpecifiedToEffectiveVersion();

    public static ProjectFacts None { get; } = new([], new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));

    // The oldest C# version any target of the project compiles with (plan 36, D3 and D4): an unconditioned
    // <LangVersion> for every target, else the lowest SDK default over the targets, else the latest (a loose file, or
    // no target read). Files are parsed with the highest (ProjectSettings.LanguageVersion); advice must fit the lowest.
    public LanguageVersion LanguageVersion =>
        ProjectSettings.ExplicitLanguageVersion(Properties.GetValueOrDefault(LangVersionName))
        ?? (TargetFrameworks.Count == 0 ? Latest : TargetFrameworks.Min(TargetFramework.DefaultLanguageVersion));

    public static ProjectFacts Of(ProjectSettings? settings) =>
        settings is null ? None : new ProjectFacts(settings.TargetFrameworks, settings.Properties);

    // An MSBuild boolean property set to `true`, case ignored.
    public bool IsTrue(string property) =>
        Properties.TryGetValue(property, out var value) && string.Equals(value.Trim(), bool.TrueString, StringComparison.OrdinalIgnoreCase);
}
