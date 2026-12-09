using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public class StylePatternsTests
{
    [Fact]
    public void BoolCompare_reports_comparison_against_a_plain_bool()
    {
        var ctx = MatchFixtures.Context("class C { void M(bool flag) { var x = flag == true; } }");
        StylePatterns.BoolCompare(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void BoolCompare_ignores_comparison_against_a_nullable_bool()
    {
        var ctx = MatchFixtures.Context("class C { void M(bool? flag) { var x = flag == true; } }");
        StylePatterns.BoolCompare(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void AbstractMixed_ignores_abstract_class_with_no_methods()
    {
        var ctx = MatchFixtures.Context("abstract class C { public abstract int P { get; } }");
        StylePatterns.AbstractMixed(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void VirtualFromCtor_ignores_constructor_outside_a_class()
    {
        var ctx = MatchFixtures.Context("struct S { public S() { } }");
        StylePatterns.VirtualFromCtor(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void SameIf_ignores_a_repeat_within_one_else_if_chain()
    {
        var ctx = MatchFixtures.Context("class C { void M(int v) { if (v == 1) { } else if (v == 2) { } else if (v == 1) { } } }");
        StylePatterns.SameIf(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void DefaultMiddle_ignores_switch_with_few_sections()
    {
        var ctx = MatchFixtures.Context(
            "class C { void M(int x) { switch (x) { case 1: break; default: break; } } }");
        StylePatterns.DefaultMiddle(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void AssignedNotReadonly_ignores_field_outside_a_class()
    {
        var ctx = MatchFixtures.Context("struct S { int x; }");
        StylePatterns.AssignedNotReadonly(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void IntDivToFloat_ignores_declarator_without_an_initializer()
    {
        var ctx = MatchFixtures.Context("class C { void M() { float x; } }");
        StylePatterns.IntDivToFloat(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void ForWrongWay_ignores_for_loop_without_an_incrementor()
    {
        var ctx = MatchFixtures.Context("class C { void M() { for (var i = 0; i < 10;) { } } }");
        StylePatterns.ForWrongWay(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Theory]
    [InlineData("for (var i = 0; i < n; j++) { }", 1)]
    [InlineData("for (var i = 0; i < n; i++) { }", 0)]
    [InlineData("for (var i = 0; i < n; i += 2) { }", 0)]
    [InlineData("for (var i = 0; i < n; Step(ref i)) { }", 0)]
    [InlineData("for (var i = 0; i < n; j = i + 1) { }", 1)]
    public void ForNoCounter_reports_an_incrementor_that_does_not_write_the_counter(string loop, int findings)
    {
        var ctx = MatchFixtures.Context($"class C {{ static void Step(ref int x) => x++; void M(int n) {{ var j = 0; {loop} }} }}");
        StylePatterns.ForNoCounter(ctx, MatchFixtures.Id);
        Assert.Equal(findings, ctx.Findings.Count);
    }

    [Theory]
    [InlineData("for (var i = 0; i < n; i++) { n = 3; }", 1)]
    [InlineData("for (var i = 0; i < n; i++) { n++; }", 1)]
    [InlineData("for (var i = 0; i < n; i++) { n += 1; }", 1)]
    [InlineData("for (var i = 0; i < n; i++) { var s = \"n = 1\"; }", 0)]
    [InlineData("for (var i = 0; i < n; i++) { var m = n; }", 0)]
    [InlineData("for (var i = 0; i < _count; i++) { _count--; }", 1)]
    [InlineData("for (var i = 0; i < _count; i++) { var m = _count; }", 0)]
    public void ForBoundChanges_reports_a_body_that_writes_the_bound(string loop, int findings)
    {
        var ctx = MatchFixtures.Context($"class C {{ int _count = 3; void M(int n) {{ {loop} }} }}");
        StylePatterns.ForBoundChanges(ctx, MatchFixtures.Id);
        Assert.Equal(findings, ctx.Findings.Count);
    }

    [Fact]
    public void ForNoCounter_ignores_for_loop_without_a_declaration()
    {
        var ctx = MatchFixtures.Context("class C { void M(int i) { for (i = 0; i < 10; i++) { } } }");
        StylePatterns.ForNoCounter(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void ForBoundChanges_ignores_for_loop_without_a_condition()
    {
        var ctx = MatchFixtures.Context("class C { void M() { for (var i = 0; ; i++) { } } }");
        StylePatterns.ForBoundChanges(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void NestedSameIf_ignores_braceless_if_body()
    {
        var ctx = MatchFixtures.Context("class C { void M(bool b) { if (b) System.Console.WriteLine(); } }");
        StylePatterns.NestedSameIf(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void StaticInGeneric_ignores_instance_field()
    {
        var ctx = MatchFixtures.Context("class C<T> { int x; }");
        StylePatterns.StaticInGeneric(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void StaticWriteInstance_ignores_static_method()
    {
        var ctx = MatchFixtures.Context("class C { static int x; static void M() { x = 1; } }");
        StylePatterns.StaticWriteInstance(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void StaticWriteCtor_ignores_constructor_outside_a_class()
    {
        var ctx = MatchFixtures.Context("struct S { public S() { } }");
        StylePatterns.StaticWriteCtor(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void StaticNoInline_ignores_instance_field()
    {
        var ctx = MatchFixtures.Context("class C { int x; }");
        StylePatterns.StaticNoInline(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void StaticNoInline_ignores_a_thread_static_field()
    {
        var ctx = MatchFixtures.Context("class C { [System.ThreadStatic] static int x; static int y; }");
        StylePatterns.StaticNoInline(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void RedundantReturn_reports_trailing_bare_return()
    {
        var ctx = MatchFixtures.Context("class C { void M() { System.Console.WriteLine(); return; } }");
        StylePatterns.RedundantReturn(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void RedundantReturn_ignores_return_that_is_not_the_last_block_statement()
    {
        var ctx = MatchFixtures.Context("class C { void M(bool b) { if (b) return; System.Console.WriteLine(); } }");
        StylePatterns.RedundantReturn(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void SelfArg_ignores_call_without_a_member_receiver()
    {
        var ctx = MatchFixtures.Context("class C { void M(int x) { Foo(x); } }");
        StylePatterns.SelfArg(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void ReplaceElement_ignores_assignment_to_a_plain_variable()
    {
        var ctx = MatchFixtures.Context("class C { void M(int x) { x = 1; } }");
        StylePatterns.ReplaceElement(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void ReplaceElement_ignores_element_assignment_with_a_non_literal_index()
    {
        var ctx = MatchFixtures.Context("class C { void M(int[] arr, int i, int x) { arr[i] = x; } }");
        StylePatterns.ReplaceElement(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void EqualsWithoutComparison_ignores_unqualified_equals_call()
    {
        var ctx = MatchFixtures.Context("class C { void M(object x) { Equals(x); } }");
        StylePatterns.EqualsWithoutComparison(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void PublicConst_ignores_static_class_with_only_const_fields()
    {
        var ctx = MatchFixtures.Context("public static class C { public const int N = 1; public const int M = 2; }");
        StylePatterns.PublicConst(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void PublicConst_flags_static_class_with_const_and_other_members()
    {
        var ctx = MatchFixtures.Context("public static class C { public const int N = 1; public static void M() { } }");
        StylePatterns.PublicConst(ctx, MatchFixtures.Id);
        Assert.NotEmpty(ctx.Findings);
    }

    [Fact]
    public void PublicConst_flags_non_static_class_with_const_fields()
    {
        var ctx = MatchFixtures.Context("public class C { public const int N = 1; }");
        StylePatterns.PublicConst(ctx, MatchFixtures.Id);
        Assert.NotEmpty(ctx.Findings);
    }

    [Theory]
    [InlineData("internal class C { public const int N = 1; }", 0)]
    [InlineData("public class O { private class C { public const int N = 1; } }", 0)]
    [InlineData("public class C { protected const int N = 1; }", 1)]
    [InlineData("public class C { private const int N = 1; }", 0)]
    public void PublicConst_reports_only_constants_another_assembly_can_reach(string source, int count)
    {
        var ctx = MatchFixtures.Context(source);
        StylePatterns.PublicConst(ctx, MatchFixtures.Id);
        Assert.Equal(count, ctx.Findings.Count);
    }

    [Fact]
    public void PublicConst_ignores_const_used_in_a_case_label()
    {
        var ctx = MatchFixtures.Context(
            "public class C { public const string A = \"a\"; void M(string s) { switch (s) { case A: break; } } }");
        StylePatterns.PublicConst(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void PublicConst_ignores_const_used_in_an_is_pattern()
    {
        var ctx = MatchFixtures.Context(
            "public class C { public const string A = \"a\"; public const string B = \"b\"; bool M(string s) => s is A or B; }");
        StylePatterns.PublicConst(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void PublicConst_ignores_const_used_in_an_attribute_argument()
    {
        var ctx = MatchFixtures.Context(
            "public class C { public const string A = \"a\"; [System.Obsolete(A)] void M() { } }");
        StylePatterns.PublicConst(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void PublicConst_flags_const_only_read_normally()
    {
        var ctx = MatchFixtures.Context(
            "public class C { public const string A = \"a\"; string M() => A; }");
        StylePatterns.PublicConst(ctx, MatchFixtures.Id);
        Assert.NotEmpty(ctx.Findings);
    }

    [Fact]
    public void AssignedNotReadonly_flags_a_field_only_ever_assigned_in_the_constructor()
    {
        var ctx = MatchFixtures.Context("class C { private int n; C(int value) { n = value; } }");
        StylePatterns.AssignedNotReadonly(ctx, MatchFixtures.Id);
        Assert.NotEmpty(ctx.Findings);
    }

    [Fact]
    public void AssignedNotReadonly_ignores_a_field_mutated_with_a_compound_assignment_later()
    {
        var ctx = MatchFixtures.Context(
            "class C { private int n; C(int value) { n = value; } void Advance(int delta) { n += delta; } }");
        StylePatterns.AssignedNotReadonly(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void AssignedNotReadonly_ignores_a_field_incremented_later()
    {
        var ctx = MatchFixtures.Context(
            "class C { private int n; C(int value) { n = value; } void Advance() { n++; } }");
        StylePatterns.AssignedNotReadonly(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Theory]
    [InlineData("public class MarkAttribute : System.Attribute { }", 1)]
    [InlineData("class BaseAttribute : System.Attribute { } sealed class MarkAttribute : BaseAttribute { }", 1)]
    [InlineData("public sealed class MarkAttribute : System.Attribute { }", 0)]
    [InlineData("public abstract class MarkAttribute : System.Attribute { }", 0)]
    [InlineData("public class Mark { }", 0)]
    [InlineData("interface I { public void M(); }", 0)]
    public void UnsealedAttribute_reports_concrete_attributes_that_are_not_sealed(string source, int count)
    {
        var ctx = MatchFixtures.Context(source);
        StylePatterns.UnsealedAttribute(ctx, MatchFixtures.Id);
        Assert.Equal(count, ctx.Findings.Count);
    }

    public static TheoryData<string, int> CloseBraceCases() => new()
    {
        { "void M()\n{\n    A(); }", 1 },
        { "void M()\n{\n    Run(() =>\n    {\n        A();\n    });\n}", 0 },
        { "void M()\n{\n    var xs = new[]\n    {\n        1,\n    };\n    do\n    {\n        A();\n    } while (false);\n}", 0 },
        { "void M() { A(); }", 0 },
        { "void M()\n{\n    A();\n}", 0 },
    };

    [Theory]
    [MemberData(nameof(CloseBraceCases))]
    public void BraceAtLineStart_reports_a_close_brace_that_follows_code_on_its_line(string member, int count)
    {
        var ctx = MatchFixtures.Context($"class C\n{{\n{member}\nvoid A() {{ }}\nvoid Run(System.Action a) {{ }}\n}}\n");
        StylePatterns.BraceAtLineStart(ctx, MatchFixtures.Id);
        Assert.Equal(count, ctx.Findings.Count);
        Assert.All(ctx.Findings, finding => Assert.Equal("    A(); }", ctx.Text.Split('\n')[finding.Line - 1]));
        Assert.All(ctx.Findings, finding => Assert.Equal(10, finding.Column));
    }

    [Theory]
    [InlineData("unsafe class C { }")]
    [InlineData("class C { unsafe void M() { } }")]
    [InlineData("class C { unsafe int* _p; }")]
    [InlineData("class C { void M() { unsafe void L() { } } }")]
    [InlineData("using unsafe P = int*; class C { }")]
    public void UnsafeCode_reports_an_unsafe_modifier_or_alias(string source)
    {
        var ctx = MatchFixtures.Context(source);
        StylePatterns.UnsafeCode(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void UnsafeCode_reports_an_unsafe_statement_where_its_statement_starts()
    {
        var ctx = MatchFixtures.Context("class C\n{\n    void M()\n    {\n        unsafe { }\n    }\n}\n");
        StylePatterns.UnsafeCode(ctx, MatchFixtures.Id);
        var finding = Assert.Single(ctx.Findings);
        Assert.Equal((5, 9), (finding.Line, finding.Column));
    }

    [Fact]
    public void UnsafeCode_reports_a_nested_unsafe_block_in_an_unsafe_method()
    {
        var ctx = MatchFixtures.Context("class C { unsafe void M() { unsafe { } } }");
        StylePatterns.UnsafeCode(ctx, MatchFixtures.Id);
        Assert.Equal(2, ctx.Findings.Count);
    }

    // `Span<T>` is .NET Core 2.1 and .NET Standard 2.1 (plan 40, D6): below it the message names the `System.Memory`
    // package.
    [Theory]
    [InlineData("netstandard2.0", true)]
    [InlineData("net48", true)]
    [InlineData("netcoreapp2.0", true)]
    [InlineData("netstandard2.1", false)]
    [InlineData("netcoreapp2.1", false)]
    [InlineData("", false)]
    public void UnsafeCode_names_the_System_Memory_package_where_a_target_lacks_spans(string tfms, bool older)
    {
        const string olderMessage = "Unsafe code should not be used. Use `Span<T>`, `Memory<T>` or `MemoryMarshal` (the `System.Memory` package on this target) instead of pointers.";
        var ctx = MatchFixtures.Context("unsafe class C { }", targetFrameworks: tfms.Split(';', StringSplitOptions.RemoveEmptyEntries));

        StylePatterns.UnsafeCode(ctx, MatchFixtures.Id);

        Assert.Equal(older ? olderMessage : MatchFixtures.Message, Assert.Single(ctx.Findings).Message);
        Assert.Equal(olderMessage, MatchFixtures.CatalogMessage("no-unsafe").Replace(" instead of pointers.", " (the `System.Memory` package on this target) instead of pointers.", StringComparison.Ordinal));
    }

    [Fact]
    public void UnsafeCode_ignores_safe_code()
    {
        var ctx = MatchFixtures.Context("class C { void M(int[] items) { checked { items[0]++; } } }");
        StylePatterns.UnsafeCode(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Theory]
    [InlineData("class C { void M() { int async = 1; } }")]
    [InlineData("class C { void M() { int await = 1; } }")]
    [InlineData("class C { void M() { int @await = 1; } }")]
    [InlineData("class C { void M() { int @async = 1; } }")]
    public void AsyncIdentifier_reports_async_or_await_as_a_name(string source)
    {
        var ctx = MatchFixtures.Context(source);
        StylePatterns.AsyncIdentifier(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void AsyncIdentifier_ignores_an_async_method_that_awaits()
    {
        var ctx = MatchFixtures.Context(
            "using System.Threading.Tasks; class C { async Task M() { await Task.Yield(); System.Func<Task> f = async () => await Task.Yield(); await f(); } }");
        StylePatterns.AsyncIdentifier(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }
}
