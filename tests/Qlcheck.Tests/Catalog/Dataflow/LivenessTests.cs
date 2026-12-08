using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.FlowAnalysis;
using Qlcheck.Languages.CSharp.Catalog.Dataflow;

namespace Qlcheck.Tests;

public sealed class LivenessTests
{
    [Theory]
    [InlineData("path = \"x\"; Write(path);", false)]
    [InlineData("if (b) path = \"x\"; Write(path);", true)]
    [InlineData("path = path.Trim(); Write(path);", true)]
    [InlineData("Write(path);", true)]
    public void Analyze_gives_a_parameter_s_liveness_at_entry(string body, bool live)
    {
        var (graph, path) = Graph(body);

        var result = Liveness.Analyze(graph);

        Assert.Equal(live, result.LiveIn[0].Contains(path));
    }

    [Fact]
    public void Analyze_lists_a_dead_store_to_a_parameter_and_a_local()
    {
        var (graph, _) = Graph("path = \"x\"; var n = 1; n = 2; Write(path + n);");

        var result = Liveness.Analyze(graph);

        Assert.Equal(["n = 1"], result.DeadStores.Select(store => store.Syntax.ToString()));
    }

    private static (ControlFlowGraph Graph, IParameterSymbol Path) Graph(string body)
    {
        var ctx = MatchFixtures.Context($$"""
            class C
            {
                void Save(string path, bool b)
                {
                    {{body}}
                }

                static void Write(string s) { }
            }
            """);
        var method = ctx.Tree.GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>().First();
        var graph = ControlFlowGraph.Create(method, ctx.Model)!;
        return (graph, ((IMethodSymbol)ctx.Model.GetDeclaredSymbol(method)!).Parameters[0]);
    }
}
