using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

internal static class MatchFixtures
{
    internal const string Id = "test-id";

    internal const string Message = "message";

    // The 1-based column of the last occurrence of text in source.
    internal static int ColumnOfLast(string source, string text)
    {
        var at = source.LastIndexOf(text, StringComparison.Ordinal);
        return at - source.LastIndexOf('\n', at);
    }

    // The one Finding: the message with the detail after it, at the column of the last occurrence of reported.
    internal static void AssertSingleAt(string source, IReadOnlyList<Finding> findings, string reported, string detail)
    {
        var finding = Assert.Single(findings);
        Assert.Equal($"{Message} {detail}", finding.Message);
        Assert.Equal(ColumnOfLast(source, reported), finding.Column);
    }

    // A source declaration of the type `init` accessors need, as a polyfill writes it (plan 36, D7).
    internal const string IsExternalInitSource = "namespace System.Runtime.CompilerServices { internal static class IsExternalInit { } }";

    // A row's message as checks.json holds it.
    internal static string CatalogMessage(string id) => CheckCatalog.Messages[id];

    // The build properties of a project with this <LangVersion>, or with none (plan 36).
    internal static IReadOnlyDictionary<string, string> Properties(string? langVersion) =>
        langVersion is null
            ? ProjectFacts.None.Properties
            : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["LangVersion"] = langVersion };

    // A project's facts from a `;`-separated target list and an optional <LangVersion>.
    internal static ProjectFacts Project(string tfms, string? langVersion = null) =>
        new(tfms.Split(';', StringSplitOptions.RemoveEmptyEntries), Properties(langVersion));

    internal static WalkContext Context(
        string source,
        string id = Id,
        string path = "Repo.cs",
        IReadOnlyList<string>? targetFrameworks = null,
        IReadOnlyDictionary<string, string>? properties = null,
        IReadOnlyList<string>? alsoSelected = null,
        IReadOnlyList<string>? otherFiles = null)
    {
        var file = new SourceFile(path, source);
        var tree = CSharpTrees.Parse(file);
        var others = (otherFiles ?? []).Select((other, i) => CSharpTrees.Parse(new SourceFile($"Other{i}.cs", other)));
        var compilation = CSharpCompilations.Create("fixture", [tree, .. others]);
        var model = compilation.GetSemanticModel(tree);
        var messages = new Dictionary<string, string>(StringComparer.Ordinal) { [id] = Message };
        foreach (var other in alsoSelected ?? [])
        {
            messages[other] = Message;
        }

        var project = new ProjectFacts(targetFrameworks ?? [], properties ?? ProjectFacts.None.Properties);
        return WalkContext.Create(file, tree, model, messages, project);
    }
}
