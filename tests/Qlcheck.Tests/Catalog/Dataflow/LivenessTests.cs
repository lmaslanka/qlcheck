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
    [InlineData("try { X(); path = \"x\"; } catch (InvalidOperationException) { } Write(path);", true)]
    [InlineData("try { X(); path = \"x\"; } catch (InvalidOperationException) when (b) { } Write(path);", true)]
    [InlineData("try { try { X(); path = \"x\"; } finally { } } catch (InvalidOperationException) { } Write(path);", true)]
    [InlineData("try { X(); try { path = \"x\"; X(); } catch (ArgumentException) { } } catch (InvalidOperationException) { } Write(path);", true)]
    [InlineData("try { path = \"x\"; } finally { } Write(path);", false)]
    [InlineData("try { X(); } catch (InvalidOperationException) { } path = \"x\"; Write(path);", false)]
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

    [Theory]
    [InlineData("var n = 1; try { X(); n = 2; } catch (InvalidOperationException) { } Write(n.ToString());")]
    [InlineData("var n = 1; try { X(); n = 2; } catch (InvalidOperationException) when (b) { } Write(n.ToString());")]
    [InlineData("var n = 1; try { try { X(); n = 2; } catch (ArgumentException) { } } catch (InvalidOperationException) { } Write(n.ToString());")]
    public void Analyze_keeps_a_store_live_when_a_catch_handler_path_reads_it(string body)
    {
        var (graph, _) = Graph(body);

        var result = Liveness.Analyze(graph);

        Assert.Empty(result.DeadStores);
    }

    [Fact]
    public void Analyze_still_lists_a_dead_store_after_the_try()
    {
        var (graph, _) = Graph("var n = 1; try { X(); } catch (InvalidOperationException) { } n = 2; n = 3; Write(n.ToString());");

        var result = Liveness.Analyze(graph);

        Assert.Equal(["n = 1", "n = 2"], result.DeadStores.Select(store => store.Syntax.ToString()));
    }

    private static (ControlFlowGraph Graph, IParameterSymbol Path) Graph(string body)
    {
        var ctx = MatchFixtures.Context($$"""
            using System;

            class C
            {
                void Save(string path, bool b)
                {
                    {{body}}
                }

                static void Write(string s) { }

                static void X() { }
            }
            """);
        var method = ctx.Tree.GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>().First();
        var graph = ControlFlowGraph.Create(method, ctx.Model)!;
        return (graph, ((IMethodSymbol)ctx.Model.GetDeclaredSymbol(method)!).Parameters[0]);
    }
}
