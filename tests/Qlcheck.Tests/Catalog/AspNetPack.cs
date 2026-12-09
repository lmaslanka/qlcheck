using Microsoft.CodeAnalysis;
using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

// Files compiled against the real Microsoft.AspNetCore.App reference pack, and Walk rows run over each of them.
internal static class AspNetPack
{
    internal static (Compilation Compilation, List<SyntaxTree> Trees) Compile(IReadOnlyList<SourceFile> files)
    {
        var trees = files.Select(file => CSharpTrees.Parse(file)).ToList();
        var compilation = CSharpCompilations.Create("Shop", trees).AddReferences(SharedFrameworks.AspNetCore());
        Assert.Empty(compilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));
        return (compilation, trees);
    }

    internal static List<Finding> Walk(Compilation compilation, IReadOnlyList<SyntaxTree> trees, IReadOnlyList<SourceFile> files, IEnumerable<(string Id, Action<WalkContext, string> Apply)> rows)
    {
        var findings = new List<Finding>();
        var all = rows.ToList();
        for (var index = 0; index < files.Count; index++)
        {
            foreach (var (id, apply) in all)
            {
                var messages = new Dictionary<string, string>(StringComparer.Ordinal) { [id] = MatchFixtures.Message };
                var ctx = WalkContext.Create(files[index], trees[index], compilation.GetSemanticModel(trees[index]), messages, ProjectFacts.None);
                apply(ctx, id);
                findings.AddRange(ctx.Findings);
            }
        }

        return findings;
    }
}
