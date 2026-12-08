// Copyright (c) qlcheck contributors.
namespace Qlcheck.Languages.CSharp.Catalog;

// What a walk row may ask about the file's project (plans 24a, D4 and D17): its target frameworks and its build
// properties. Empty for a loose file.
internal sealed record ProjectFacts(IReadOnlyList<string> TargetFrameworks, IReadOnlyDictionary<string, string> Properties)
{
    public static ProjectFacts None { get; } = new([], new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));

    public static ProjectFacts Of(ProjectSettings? settings) =>
        settings is null ? None : new ProjectFacts(settings.TargetFrameworks, settings.Properties);

    // An MSBuild boolean property set to `true`, case ignored.
    public bool IsTrue(string property) =>
        Properties.TryGetValue(property, out var value) && string.Equals(value.Trim(), bool.TrueString, StringComparison.OrdinalIgnoreCase);
}
