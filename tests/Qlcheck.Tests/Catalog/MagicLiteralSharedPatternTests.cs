using Microsoft.CodeAnalysis;
using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public class MagicLiteralSharedPatternTests
{
    private const string Id = "magic-literal-shared";

    private const string CompilationName = "fixture";

    private const string FileA = "A.cs";

    private const string FileB = "B.cs";

    private const int Two = 2;

    private const string FileC = "C.cs";

    private const string Checker = """
        namespace Sample
        {
            static class Check { public static void Equal(string expected, string actual) { } }
        }
        """;

    private const string Order = """
        namespace Sample
        {
            class Order { public string Status { get; set; } public string Note { get; set; } }
            class Door { public string State { get; set; } }
            static class OrderStatus { public const string Shipped = "shipped"; }
        }
        """;

    private static IReadOnlyList<Finding> Run(params (string Path, string Source)[] files) =>
        RunWithIncluded(files.Select(file => file.Path), files);

    private static IReadOnlyList<Finding> RunWithIncluded(
        IEnumerable<string> included,
        params (string Path, string Source)[] files)
    {
        var trees = Parse(files);
        var reported = included.ToHashSet(StringComparer.OrdinalIgnoreCase);
        return Apply(CSharpCompilations.Create(CompilationName, trees), trees.Where(tree => reported.Contains(tree.FilePath)));
    }

    private static List<SyntaxTree> Parse((string Path, string Source)[] files) =>
        files.Select(file => CSharpTrees.Parse(new SourceFile(file.Path, file.Source))).ToList();

    private static List<Finding> Apply(Compilation compilation, IEnumerable<SyntaxTree> reportable)
    {
        var messages = new Dictionary<string, string>(StringComparer.Ordinal) { [Id] = "message" };
        var ctx = new CompilationContext(compilation, reportable.ToHashSet(), messages);
        MagicLiteralSharedPattern.Apply(ctx, Id);
        return ctx.Findings;
    }

    [Fact]
    public void Reports_literal_when_a_const_is_already_used_for_the_same_target()
    {
        const string a = """
            namespace Sample
            {
                class A { bool M(Order o) => o.Status == OrderStatus.Shipped; }
            }
            """;
        const string b = """
            namespace Sample
            {
                class B { void M(Order o) => o.Status = "shipped"; }
            }
            """;

        var finding = Assert.Single(Run(("Order.cs", Order), (FileA, a), (FileB, b)));
        Assert.Equal(FileB, finding.File);
        Assert.Equal("OrderStatus.Shipped", finding.Replacement);
        Assert.Equal(
            MagicLiteralSharedPattern.ExistingMessage("Magic string \"shipped\"", "OrderStatus.Shipped", "Order.Status"),
            finding.Message);
    }

    [Fact]
    public void Ignores_const_value_used_for_a_different_target()
    {
        const string a = """
            namespace Sample
            {
                class A { bool M(Order o) => o.Status == OrderStatus.Shipped; }
            }
            """;
        const string b = """
            namespace Sample
            {
                class B { void M(Order o) => o.Note = "shipped"; }
            }
            """;

        Assert.Empty(Run(("Order.cs", Order), (FileA, a), (FileB, b)));
    }

    [Fact]
    public void Reports_same_literal_for_same_target_in_two_files()
    {
        const string a = """
            namespace Sample
            {
                class A { bool M(Order o) => o.Status == "open"; }
            }
            """;
        const string b = """
            namespace Sample
            {
                class B { void M(Order o) => o.Status = "open"; }
            }
            """;

        var findings = Run(("Order.cs", Order), (FileA, a), (FileB, b));
        Assert.Equal(Two, findings.Count);
        var inA = Assert.Single(findings, finding => finding.File == FileA);
        Assert.Equal(
            MagicLiteralSharedPattern.SharedMessage("Magic string \"open\"", "Order.Status", Two, FileB),
            inA.Message);
        Assert.Null(inA.Replacement);
    }

    [Fact]
    public void Ignores_same_literal_for_different_targets()
    {
        const string a = """
            namespace Sample
            {
                class A { bool M(Order o) => o.Status == "open"; }
            }
            """;
        const string b = """
            namespace Sample
            {
                class B { bool M(Door d) => d.State == "open"; }
            }
            """;

        Assert.Empty(Run(("Order.cs", Order), (FileA, a), (FileB, b)));
    }

    [Fact]
    public void Ignores_repeats_within_one_file()
    {
        const string a = """
            namespace Sample
            {
                class A
                {
                    bool M(Order o) => o.Status == "open";
                    void N(Order o) => o.Status = "open";
                }
            }
            """;

        Assert.Empty(Run(("Order.cs", Order), (FileA, a)));
    }

    [Fact]
    public void Counts_excluded_files_but_reports_only_included_ones()
    {
        const string a = """
            namespace Sample
            {
                class A { bool M(Order o) => o.Status == "open"; }
            }
            """;
        const string b = """
            namespace Sample
            {
                class B { void M(Order o) => o.Status = "open"; }
            }
            """;

        var finding = Assert.Single(RunWithIncluded([FileA], ("Order.cs", Order), (FileA, a), (FileB, b)));
        Assert.Equal(FileA, finding.File);
    }

    [Fact]
    public void Matches_method_parameter_targets()
    {
        const string api = """
            namespace Sample
            {
                class Config { public string Get(string key) => key; public string Other(string key) => key; }
            }
            """;
        const string a = """
            namespace Sample
            {
                class A { string M(Config c) => c.Get("timeout"); }
            }
            """;
        const string b = """
            namespace Sample
            {
                class B { string M(Config c) => c.Get(key: "timeout"); string N(Config c) => c.Other("timeout"); }
            }
            """;

        var findings = Run(("Config.cs", api), (FileA, a), (FileB, b));
        Assert.Equal(Two, findings.Count);
        Assert.All(findings, finding => Assert.Contains("Config.Get(string)", finding.Message, StringComparison.Ordinal));
    }

    [Fact]
    public void Matches_indexer_targets()
    {
        const string a = """
            namespace Sample
            {
                class A { int M(System.Collections.Generic.Dictionary<string, int> d) => d["retries"]; }
            }
            """;
        const string b = """
            namespace Sample
            {
                class B { void M(System.Collections.Generic.Dictionary<string, int> d) => d["retries"] = 3; }
            }
            """;

        Assert.Equal(Two, Run((FileA, a), (FileB, b)).Count);
    }

    [Fact]
    public void Matches_pattern_and_case_targets_against_existing_const()
    {
        const string a = """
            namespace Sample
            {
                class A
                {
                    int M(Order o)
                    {
                        switch (o.Status)
                        {
                            case OrderStatus.Shipped: return 2;
                            default: return 0;
                        }
                    }
                }
            }
            """;
        const string b = """
            namespace Sample
            {
                class B
                {
                    bool M(Order o) => o.Status is "shipped";
                    int N(Order o) => o.Status switch { "shipped" => 2, _ => 0 };
                }
            }
            """;

        var findings = Run(("Order.cs", Order), (FileA, a), (FileB, b));
        Assert.Equal(Two, findings.Count);
        Assert.All(findings, finding => Assert.Equal("OrderStatus.Shipped", finding.Replacement));
    }

    [Fact]
    public void Matches_negative_numbers_as_one_value()
    {
        const string api = """
            namespace Sample
            {
                class Box { public int Offset { get; set; } public const int Back = -5; }
            }
            """;
        const string a = """
            namespace Sample
            {
                class A { bool M(Box b) => b.Offset == Box.Back; void N(Box b) => b.Offset = -5; }
            }
            """;

        var finding = Assert.Single(Run(("Box.cs", api), (FileA, a)));
        Assert.Equal("Box.Back", finding.Replacement);
        Assert.Contains("Magic number -5", finding.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Ignores_a_password_shared_across_files()
    {
        const string options = """
            namespace Sample
            {
                class Options { public string Password { get; set; } }
            }
            """;
        const string a = """
            namespace Sample
            {
                class A { void M(Options o) => o.Password = "Hunter2!"; }
            }
            """;
        const string b = """
            namespace Sample
            {
                class B { void M(Options o) => o.Password = "Hunter2!"; }
            }
            """;

        Assert.Empty(Run(("Options.cs", options), (FileA, a), (FileB, b)));
    }

    [Fact]
    public void Never_names_a_const_that_is_not_accessible_at_the_use()
    {
        const string a = """
            namespace Sample
            {
                class A { private const string Open = "open"; void M(Order o) => o.Status = Open; }
            }
            """;
        const string b = """
            namespace Sample
            {
                class B { void M(Order o) => o.Status = "open"; }
            }
            """;
        const string c = """
            namespace Sample
            {
                class C { void M(Order o) => o.Status = "open"; }
            }
            """;

        Assert.Empty(Run(("Order.cs", Order), (FileA, a), (FileB, b)));
        var findings = Run(("Order.cs", Order), (FileA, a), (FileB, b), (FileC, c));
        Assert.Equal(Two, findings.Count);
        Assert.All(findings, finding => Assert.DoesNotContain("A.Open", finding.Message, StringComparison.Ordinal));
    }

    [Fact]
    public void Skips_a_target_fed_many_different_values()
    {
        var findings = Run(Feeding(Thresholds.SharedLiteralSinkValues + 1));

        Assert.Empty(findings);
    }

    [Fact]
    public void Reports_a_target_fed_up_to_the_sink_threshold()
    {
        var findings = Run(Feeding(Thresholds.SharedLiteralSinkValues));

        Assert.Equal(Two, findings.Count);
    }

    [Fact]
    public void Ignores_a_parameter_typed_by_a_type_parameter()
    {
        const string same = """
            namespace Sample
            {
                static class Check { public static void Same<T>(T expected, T actual) { } }
            }
            """;
        const string a = """
            namespace Sample
            {
                class A { void M(int n) => Check.Same(7, n); }
            }
            """;
        const string b = """
            namespace Sample
            {
                class B { void M(int n) => Check.Same(7, n); }
            }
            """;

        Assert.Empty(Run(("Check.cs", same), (FileA, a), (FileB, b)));
    }

    [Fact]
    public void Ignores_literals_and_consts_in_generated_code()
    {
        const string a = """
            namespace Sample
            {
                class A { void M(Order o) => o.Status = "open"; }
            }
            """;
        const string generated = """
            namespace Sample
            {
                static class GeneratedStatus { public const string Open = "open"; }
                class G { bool M(Order o) { o.Status = "open"; return o.Status == GeneratedStatus.Open; } }
            }
            """;
        var trees = Parse([("Order.cs", Order), (FileA, a)]);
        var compilation = CSharpCompilations.RunGenerators(
            CSharpCompilations.Create(CompilationName, trees),
            [new FixedSourceGenerator("G.g.cs", generated).AsSourceGenerator()]);

        var findings = Apply(compilation, trees);

        Assert.Contains(compilation.SyntaxTrees, CSharpCompilations.IsGenerated);
        Assert.Empty(findings);
    }

    // Check.Equal's `expected` gets "shared" in two files plus distinct values up to `values` in all.
    private static (string Path, string Source)[] Feeding(int values)
    {
        var others = string.Join(" ", Enumerable.Range(1, values - 1).Select(n => $"Check.Equal(\"v{n}\", s);"));
        var a = $$"""
            namespace Sample
            {
                class A { void M(string s) { Check.Equal("shared", s); {{others}} } }
            }
            """;
        const string b = """
            namespace Sample
            {
                class B { void M(string s) => Check.Equal("shared", s); }
            }
            """;
        return [("Check.cs", Checker), (FileA, a), (FileB, b)];
    }
}
