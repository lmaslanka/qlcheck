using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.FlowAnalysis;
using Microsoft.CodeAnalysis.Operations;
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

    [Theory]
    [InlineData("_f = 1; return _f;", false)]
    [InlineData("this._f = 1; return this._f;", false)]
    [InlineData("_f = b ? 1 : 2; return _f;", false)]
    [InlineData("if (b) { _f = 1; } else { _f = 2; } return _f;", false)]
    [InlineData("return _f;", true)]
    [InlineData("_f += 1; return _f;", true)]
    [InlineData("_f += b ? 1 : 2; return 0;", true)]
    [InlineData("Twice(_f + (b ? 1 : 2)); _f = 1; return _f;", true)]
    [InlineData("other._f = 1; return _f;", true)]
    [InlineData("var c = new C { _f = 1 }; return _f;", true)]
    public void Analyze_with_fields_gives_a_field_of_this_s_liveness_at_entry(string body, bool live)
    {
        var (graph, field) = FieldGraph(body);

        var result = Liveness.Analyze(graph, fields: candidate => SymbolEqualityComparer.Default.Equals(candidate, field));

        Assert.Equal(live, result.LiveIn[0].Contains(field));
    }

    [Fact]
    public void Analyze_with_fields_lists_a_dead_store_to_a_field_of_this_only()
    {
        var (graph, field) = FieldGraph("_f = 1; _f = 2; var c = new C { _f = 3 }; return _f + c._f;");

        var result = Liveness.Analyze(graph, fields: candidate => SymbolEqualityComparer.Default.Equals(candidate, field));

        Assert.Equal(["_f = 1"], result.DeadStores.Select(store => store.Syntax.ToString()));
    }

    [Theory]
    [InlineData("_f = 1; H(); return _f;", true)]
    [InlineData("_f = 1; Use(_f); H(); return 0;", false)]
    [InlineData("_f = 1; Use(_f); H(); _f = 2; return _f;", false)]
    [InlineData("_f = 1; return Twice(_f);", false)]
    public void Analyze_with_a_barrier_lists_the_fields_live_right_after_it(string body, bool crosses)
    {
        var (graph, field) = FieldGraph(body);

        var result = Liveness.Analyze(
            graph,
            fields: candidate => SymbolEqualityComparer.Default.Equals(candidate, field),
            barrier: operation => operation is IInvocationOperation { TargetMethod.Name: "H" or "Twice" });

        Assert.Equal(crosses, result.CrossBarrier.Contains(field));
    }

    [Fact]
    public void Analyze_without_fields_tracks_no_field()
    {
        var (graph, field) = FieldGraph("_f = 1; _f = 2; H(); return _f;");

        var result = Liveness.Analyze(graph);

        Assert.Empty(result.DeadStores);
        Assert.DoesNotContain(field, result.LiveIn[0]);
        Assert.Empty(result.CrossBarrier);
    }

    private static (ControlFlowGraph Graph, IFieldSymbol Field) FieldGraph(string body)
    {
        var ctx = MatchFixtures.Context($$"""
            class C
            {
                private int _f;
                private C other = new();

                int M(bool b)
                {
                    {{body}}
                }

                void H() { }

                int Twice(int v) => v * 2;

                static void Use(int v) { }
            }
            """);
        var method = ctx.Tree.GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>().First();
        var graph = ControlFlowGraph.Create(method, ctx.Model)!;
        var field = ctx.Tree.GetRoot().DescendantNodes().OfType<VariableDeclaratorSyntax>().First();
        return (graph, (IFieldSymbol)ctx.Model.GetDeclaredSymbol(field)!);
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
