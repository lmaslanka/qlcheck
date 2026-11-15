using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public class PatternsTests
{
    [Fact]
    public void SuffixFlags_reports_enum_ending_in_flags()
    {
        var ctx = MatchFixtures.Context("enum ColorFlags { None }");
        Patterns.SuffixFlags(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void SuffixEnum_reports_enum_ending_in_enum()
    {
        var ctx = MatchFixtures.Context("enum ColorEnum { None }");
        Patterns.SuffixEnum(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void ConstantReturn_ignores_expression_bodied_method()
    {
        var ctx = MatchFixtures.Context("class C { int M() => 1; }");
        Patterns.ConstantReturn(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void ConstantReturn_ignores_method_returning_different_literals()
    {
        var ctx = MatchFixtures.Context("class C { int M(bool b) { if (b) { return 1; } return 2; } }");
        Patterns.ConstantReturn(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void ElseRequired_ignores_if_without_an_else()
    {
        var ctx = MatchFixtures.Context("class C { void M(bool b) { if (b) { } } }");
        Patterns.ElseRequired(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void IdenticalBranch_ignores_if_without_an_else()
    {
        var ctx = MatchFixtures.Context("class C { void M(bool b) { if (b) { } } }");
        Patterns.IdenticalBranch(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void OneStatement_ignores_lines_matching_for_get_and_set_accessors()
    {
        var ctx = MatchFixtures.Context(
            """
            class C
            {
                int P
                {
                    get;
                    set;
                }

                void M()
                {
                    for (var i = 0; i < 10; i++) { }
                }
            }
            """);
        Patterns.OneStatement(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void OneStatement_ignores_semicolons_inside_string_literals()
    {
        var ctx = MatchFixtures.Context(
            """
            class C
            {
                const string Sql = "LOCK TABLE users IN EXCLUSIVE MODE;";
                const string ConnectionString = "Host=x;Database=y;";
                const string ContentType = "text/csv; charset=utf-8";
            }
            """);
        Patterns.OneStatement(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void OneStatement_ignores_a_for_loop_with_its_body_on_the_same_line()
    {
        var ctx = MatchFixtures.Context(
            """
            class C
            {
                void M()
                {
                    for (var i = 0; i < 10; i++) DoWork();
                }

                void DoWork() { }
            }
            """);
        Patterns.OneStatement(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void OneStatement_ignores_get_and_set_accessors_on_the_same_line()
    {
        var ctx = MatchFixtures.Context("class C { int P { get; set; } }");
        Patterns.OneStatement(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void OneStatement_reports_two_real_statements_on_one_line()
    {
        var ctx = MatchFixtures.Context(
            """
            class C
            {
                void M()
                {
                    return; return;
                }
            }
            """);
        Patterns.OneStatement(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void DateTimeMissingKind_reports_construction_with_no_kind_argument()
    {
        var ctx = MatchFixtures.Context("class C { DateTime M() => new DateTime(2024, 1, 1); }");
        Patterns.DateTimeMissingKind(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void DateTimeMissingKind_ignores_construction_with_a_kind_argument()
    {
        var ctx = MatchFixtures.Context(
            "class C { DateTime M() => new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc); }");
        Patterns.DateTimeMissingKind(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void DateTimeMissingKind_ignores_a_call_to_specify_kind()
    {
        var ctx = MatchFixtures.Context(
            "class C { DateTime M(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc); }");
        Patterns.DateTimeMissingKind(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void EmptyClass_reports_a_class_with_no_members()
    {
        var ctx = MatchFixtures.Context("class C { }");
        Patterns.EmptyClass(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void EmptyClass_ignores_a_marker_exception_type()
    {
        var ctx = MatchFixtures.Context("class MyMarkerException : Exception { }");
        Patterns.EmptyClass(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void EmptyClass_ignores_an_exception_type_deeper_in_the_hierarchy()
    {
        var ctx = MatchFixtures.Context(
            """
            class AppException : Exception
            {
                public AppException(string message) : base(message) { }
            }

            class SpecificException : AppException
            {
            }
            """);
        Patterns.EmptyClass(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void SealedProtected_reports_protected_method_with_no_override()
    {
        var ctx = MatchFixtures.Context("sealed class C { protected void M() { } }");
        Patterns.SealedProtected(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void SealedProtected_ignores_protected_override_required_by_the_base_member()
    {
        var ctx = MatchFixtures.Context(
            """
            abstract class Base
            {
                protected abstract void M();
            }

            sealed class C : Base
            {
                protected override void M() { }
            }
            """);
        Patterns.SealedProtected(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void PublicField_ignores_static_class_with_only_public_const_fields()
    {
        var ctx = MatchFixtures.Context("static class C { public const int N = 1; public const int M = 2; }");
        Patterns.PublicField(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void PublicField_flags_static_class_with_public_field_and_other_members()
    {
        var ctx = MatchFixtures.Context("static class C { public const int N = 1; public static void M() { } }");
        Patterns.PublicField(ctx, MatchFixtures.Id);
        Assert.NotEmpty(ctx.Findings);
    }

    [Fact]
    public void PublicField_flags_non_static_class_with_a_public_field()
    {
        var ctx = MatchFixtures.Context("class C { public int Value; }");
        Patterns.PublicField(ctx, MatchFixtures.Id);
        Assert.NotEmpty(ctx.Findings);
    }

    [Fact]
    public void PublicField_ignores_static_class_with_consts_and_a_public_static_field()
    {
        var ctx = MatchFixtures.Context(
            "static class C { public const string A = \"a\"; public static readonly string[] Keys = [A]; }");
        Patterns.PublicField(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void FieldPrivate_ignores_static_class_with_consts_and_a_public_static_field()
    {
        var ctx = MatchFixtures.Context(
            "static class C { public const string A = \"a\"; public static readonly string[] Keys = [A]; }");
        Patterns.FieldPrivate(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void FieldPrivate_flags_static_class_with_a_public_field_and_a_method()
    {
        var ctx = MatchFixtures.Context(
            "static class C { public static readonly string[] Keys = []; public static void M() { } }");
        Patterns.FieldPrivate(ctx, MatchFixtures.Id);
        Assert.NotEmpty(ctx.Findings);
    }

    [Fact]
    public void FieldPrivate_flags_non_static_class_with_a_public_field()
    {
        var ctx = MatchFixtures.Context("class C { public readonly int Value; }");
        Patterns.FieldPrivate(ctx, MatchFixtures.Id);
        Assert.NotEmpty(ctx.Findings);
    }

    [Fact]
    public void AsyncSuffix_ignores_the_entry_point_Main_method()
    {
        var ctx = MatchFixtures.Context("class Program { static async System.Threading.Tasks.Task Main() { } }");
        Patterns.AsyncSuffix(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void AsyncSuffix_flags_other_async_methods_missing_the_suffix()
    {
        var ctx = MatchFixtures.Context("class C { async System.Threading.Tasks.Task Run() { } }");
        Patterns.AsyncSuffix(ctx, MatchFixtures.Id);
        Assert.NotEmpty(ctx.Findings);
    }

    [Theory]
    [InlineData("new StringWriter()")]
    [InlineData("new StringReader(\"text\")")]
    [InlineData("new MemoryStream()")]
    public void DisposeCreated_ignores_types_whose_dispose_releases_nothing(string creation)
    {
        var ctx = MatchFixtures.Context($"using System.IO; class C {{ void M() {{ var item = {creation}; }} }}");
        Patterns.DisposeCreated(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void DisposeCreated_reports_an_undisposed_file_stream()
    {
        var ctx = MatchFixtures.Context(
            "using System.IO; class C { void M() { var stream = new FileStream(\"a\", FileMode.Open); } }");
        Patterns.DisposeCreated(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void DisposeCreated_reports_a_type_derived_from_one_that_releases_nothing()
    {
        var ctx = MatchFixtures.Context(
            "using System.IO; class Pooled : MemoryStream { } class C { void M() { var stream = new Pooled(); } }");
        Patterns.DisposeCreated(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void DisposeCreated_does_not_match_an_unresolved_type_by_name()
    {
        var ctx = MatchFixtures.Context("class C { void M() { var stream = new MemoryStream(); } }");
        Patterns.DisposeCreated(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void DisposeCreated_ignores_a_disposable_returned_from_a_lambda_expression_body()
    {
        var ctx = MatchFixtures.Context(
            "using System; using System.IO; class C { void M(Func<int, Stream> f) { M(x => new FileStream(\"a\", FileMode.Open)); } }");
        Patterns.DisposeCreated(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void DisposeCreated_flags_a_disposable_created_and_discarded_inside_a_lambda_block()
    {
        var ctx = MatchFixtures.Context(
            "using System; using System.IO; class C { void M(Action a) { M(() => { new FileStream(\"a\", FileMode.Open); }); } }");
        Patterns.DisposeCreated(ctx, MatchFixtures.Id);
        Assert.NotEmpty(ctx.Findings);
    }

    [Theory]
    [InlineData("if (a) { A(); } else if (b) { A(); }", 0)]
    [InlineData("if (a) { A(); } else if (b) { A(); } else { A(); }", 0)]
    [InlineData("if (a) { A(); } else A();", 1)]
    [InlineData("if (a) A();", 1)]
    public void Braces_does_not_count_else_if_as_a_braceless_body(string statement, int count)
    {
        var ctx = MatchFixtures.Context($"class C {{ void M(bool a, bool b) {{ {statement} }} void A() {{ }} }}");
        Patterns.Braces(ctx, MatchFixtures.Id);
        Assert.Equal(count, ctx.Findings.Count);
    }

    public static TheoryData<string, int> MisleadingIndentCases() => new()
    {
        { "if (flag)\n        A();\n        B();", 1 },
        { "if (flag)\n        A();\n    else\n        A();\n        B();", 1 },
        { "if (flag)\n        A();\n    else if (!flag)\n        A();\n        B();", 1 },
        { "for (var i = 0; i < 2; i++)\n        A();\n        B();", 1 },
        { "foreach (var x in new[] { 1 })\n        A();\n        B();", 1 },
        { "while (flag)\n        A();\n        B();", 1 },
        { "if (flag)\n        A();\n    B();", 0 },
        { "if (flag) A();\n    B();", 0 },
        { "if (flag)\n    {\n        A();\n    }\n    B();", 0 },
        { "if (flag)\n        A();\n    else if (!flag)\n        A();\n    B();", 0 },
    };

    [Theory]
    [MemberData(nameof(MisleadingIndentCases))]
    public void MultilineWithoutBraces_reports_a_statement_indented_like_a_braceless_body(string body, int count)
    {
        var ctx = MatchFixtures.Context($"class C\n{{\nvoid M(bool flag)\n{{\n    {body}\n}}\nvoid A() {{ }}\nvoid B() {{ }}\n}}\n");
        Patterns.MultilineWithoutBraces(ctx, MatchFixtures.Id);
        Assert.Equal(count, ctx.Findings.Count);
        Assert.All(ctx.Findings, finding => Assert.Contains("B()", ctx.Text.Split('\n')[finding.Line - 1], StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("public class C { public List<int> M() => new(); }", 1)]
    [InlineData("public class C { public void M(List<int> items) { } }", 1)]
    [InlineData("public class C { public List<int> Items { get; } = []; }", 1)]
    [InlineData("public class C { protected List<int> M() => new(); }", 1)]
    [InlineData("public interface I { List<int> M(); }", 1)]
    [InlineData("internal class C { public List<int> M() => new(); }", 0)]
    [InlineData("class C { public List<int> Items { get; } = []; }", 0)]
    [InlineData("public class O { private sealed class C { public List<int> Items { get; } = []; } }", 0)]
    [InlineData("public class C { private List<int> M() => new(); }", 0)]
    public void ListInPublicApi_reports_only_members_another_assembly_can_reach(string source, int count)
    {
        var ctx = MatchFixtures.Context($"using System.Collections.Generic;\n{source}");
        Patterns.ListInPublicApi(ctx, MatchFixtures.Id);
        Assert.Equal(count, ctx.Findings.Count);
    }
}
