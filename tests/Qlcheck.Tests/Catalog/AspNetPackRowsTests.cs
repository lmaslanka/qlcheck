using Microsoft.CodeAnalysis;
using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

// The ASP.NET Core rows of plan 29 against the real Microsoft.AspNetCore.App reference pack, so the qualified names they
// match are checked against the real assemblies and not only against AspNetCoreStubs.
public sealed class AspNetPackRowsTests
{
    private const string RequiredValueInput = "required-value-input";

    private const string ControllerFile = """
        using Microsoft.AspNetCore.Mvc;

        namespace Shop;

        [ApiController]
        [Route("api/orders")]
        public class OrdersController : ControllerBase
        {
            [HttpGet("/all")]
            public IActionResult All() => Ok();

            public IActionResult Search() => Ok(Request.Query["term"].ToString());

            [HttpPost]
            public IActionResult Create([FromBody] NewOrder order) => Ok(order);
        }
        """;

    private const string ModelFile = """
        namespace Shop;

        public class NewOrder
        {
            public int Quantity { get; set; }

            public string Note { get; set; } = "";
        }
        """;

    private const string ProgramFile = """
        using Microsoft.AspNetCore.Builder;

        namespace Shop;

        public static class Program
        {
            public static void Main(string[] args)
            {
                var app = WebApplication.Create(args);
                app.MapGet("health\\live", () => "ok");
                app.Run();
            }
        }
        """;

    private static readonly (string Id, Action<WalkContext, string> Apply)[] WalkRows =
    [
        ("model-binding", ModelBindingPattern.Apply),
        ("no-backslash-route", BackslashRoutePattern.Apply),
        ("no-rooted-action-route", RootedActionRoutePattern.Apply),
        ("http-verb-attribute", HttpVerbAttributePattern.Apply),
    ];

    [AspNetPackFact]
    public void The_aspnetcore_rows_match_the_real_reference_pack()
    {
        var files = new[] { new SourceFile("OrdersController.cs", ControllerFile), new SourceFile("NewOrder.cs", ModelFile), new SourceFile("Program.cs", ProgramFile) };
        var trees = files.Select(file => CSharpTrees.Parse(file)).ToList();
        var compilation = CSharpCompilations.Create("Shop", trees).AddReferences(SharedFrameworks.AspNetCore());
        Assert.Empty(compilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));

        var findings = new List<Finding>();
        for (var index = 0; index < files.Length; index++)
        {
            foreach (var (id, apply) in WalkRows)
            {
                var messages = new Dictionary<string, string>(StringComparer.Ordinal) { [id] = MatchFixtures.Message };
                var ctx = WalkContext.Create(files[index], trees[index], compilation.GetSemanticModel(trees[index]), messages, ProjectFacts.None);
                apply(ctx, id);
                findings.AddRange(ctx.Findings);
            }
        }

        var compilationContext = new CompilationContext(compilation, trees.ToHashSet(), new Dictionary<string, string>(StringComparer.Ordinal) { [RequiredValueInput] = MatchFixtures.Message });
        RequiredValueInputPattern.Apply(compilationContext, RequiredValueInput);
        findings.AddRange(compilationContext.Findings);

        Assert.Equal(
            ["http-verb-attribute OrdersController.cs", "model-binding OrdersController.cs", "no-backslash-route Program.cs", "no-rooted-action-route OrdersController.cs", "required-value-input NewOrder.cs"],
            findings.Select(finding => $"{finding.Check} {finding.File}").Order());
    }
}
