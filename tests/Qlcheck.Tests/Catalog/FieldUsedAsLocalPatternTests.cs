using System.Text.RegularExpressions;
using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class FieldUsedAsLocalPatternTests
{
    private const string Field = "_x";

    private const string EfStubs = """
        namespace Microsoft.EntityFrameworkCore
        {
            public class DbContext { }
            public class DbSet<T> { }
        }
        """;

    [Theory]
    [InlineData("private int _x; public int Scale(int value) { _x = value * 2; return _x; }", "`Scale`")]
    [InlineData("private int _x; int M(bool b) { if (b) { _x = 1; } else { _x = 2; } return _x; }", "`M`")]
    [InlineData("private int _x; int M(bool b) { _x = b ? 1 : 2; return _x; }", "`M`")]
    [InlineData("private int _x; int A(int a) { _x = a; return _x; } int B(int b) { this._x = b + 1; return this._x * 2; }", "`A` and `B`")]
    [InlineData("private int _x; int P { get { _x = 4; return _x; } }", "`P`")]
    [InlineData("private int _x = 5; int M(int a) { _x = a; return _x; }", "`M`")]
    [InlineData("private StringBuilder _x = new(); string M(string s) { _x = new StringBuilder(); _x.Append(s); return _x.ToString(); }", "`M`")]
    [InlineData("private int _x; int M(int a) { try { _x = a; return _x; } catch (InvalidOperationException) { return 0; } }", "`M`")]
    [InlineData("private int _x; int Count { get; set; } int M(int a) { _x = a; Count = 3; return _x + Count; }", "`M`")]
    [InlineData("private int _x; int M(int a) { _x = a; Use(_x); X(); return 0; }", "`M`")]
    [InlineData("private int _x; int M(int[] items) { _x = 1; var n = items.Select(i => i * 2).Count(); return _x + n; }", "`M`")]
    [InlineData("private int _x; int A(int a) { _x = a; return _x; } int B(int a) { _x = a; return _x; } int D(int a) { _x = a; return _x; } int E(int a) { _x = a; return _x; }", "`A`, `B`, `D` and 1 more")]
    public void A_field_every_member_writes_before_reading_is_reported(string members, string names)
    {
        var source = Class(members);

        var findings = Run(source);

        AssertAtDeclaration(source, findings, $"Every use is a local in {names}.");
    }

    [Fact]
    public void The_members_of_every_part_of_a_partial_class_count()
    {
        const string source = "partial class C { private int _x; int A(int a) { _x = a; return _x; } }";

        var findings = Run(source, otherFiles: ["partial class C { int B(int b) { _x = b; return _x; } }"]);

        AssertAtDeclaration(source, findings, "Every use is a local in `A` and `B`.");
    }

    [Fact]
    public void A_read_before_the_write_in_another_part_keeps_the_field()
    {
        var findings = Run(
            "partial class C { private int _x; int A(int a) { _x = a; return _x; } }",
            otherFiles: ["partial class C { int B() => _x; }"]);

        Assert.Empty(findings);
    }

    [Theory]
    [InlineData("private int _x; int M(bool b) { if (b) { _x = 1; } return _x; }")]
    [InlineData("private int _x; int M(int a) { _x += a; return _x; }")]
    [InlineData("private string? _x; string M(string d) { _x ??= d; return _x; }")]
    [InlineData("private int _x; int M(int a) { _x = a; H(); return _x; } void H() { _x = 3; Use(_x); }")]
    [InlineData("private int _x; int M(int a) { _x = a; this.H(); return _x; } void H() { _x = 3; Use(_x); }")]
    [InlineData("private int _x; int M(int a) { _x = a; var p = P; return _x + p; } int P { get { _x = 2; return _x; } }")]
    [InlineData("private int _x; int M(int a) { _x = a; Register(this); return _x; }")]
    [InlineData("private int _x; int M(int a) { _x = a; _ = new Holder(this); return _x; }")]
    [InlineData("private int _x; private Action _cb = () => { }; int M(int a) { _x = a; _cb(); return _x; }")]
    [InlineData("private int _x; private Action? _cb; int M(int a) { _x = a; _cb?.Invoke(); return _x; }")]
    [InlineData("private int _x; event Action? Changed; int M(int a) { _x = a; Changed?.Invoke(); return _x; }")]
    [InlineData("private int _x; int M(int a, List<int> items) { _x = a; items.ForEach(i => X()); return _x; }")]
    [InlineData("private int _x; int M(int a, List<int> items) { _x = a; items.ForEach(Bump); return _x; } void Bump(int i) { _x = i; Use(_x); }")]
    [InlineData("private int _x; int M(int a) { _x = a; Local(); return _x; void Local() => X(); }")]
    [InlineData("private bool _x; async Task Run() { _x = false; while (!_x) { await Task.Delay(1); } } void Stop() { _x = true; Use(_x ? 1 : 0); }")]
    [InlineData("private int _x; IEnumerable<int> Gen() { _x = 1; yield return 0; yield return _x; }")]
    [InlineData("private bool _x; bool Run() { _x = false; return _x; } void Stop() => _x = true;")]
    [InlineData("private int _x; int M(int a) { _x = 1; _x = a; return _x; }")]
    [InlineData("private int _x; int M() { try { X(); _x = 1; } catch (InvalidOperationException) { } return _x; }")]
    [InlineData("private int _x; int M(int a) { _x = a; Func<int> f = () => _x; return f(); }")]
    [InlineData("private int _x; int M(int a) { _x = a; return Get(); int Get() => _x; }")]
    [InlineData("private int _x; int M(C other, int a) { _x = a; other._x = 1; return _x; }")]
    [InlineData("private int _x; C Make() { var c = new C { _x = 1 }; _x = 2; Use(_x); return c; }")]
    [InlineData("private int _x; int M() { _x = 1; Touch(ref _x); return _x; }")]
    [InlineData("private int _x; int M(string s) { int.TryParse(s, out _x); return _x; }")]
    [InlineData("private int _x; int M() { _x = 0; Interlocked.Increment(ref _x); return _x; }")]
    [InlineData("private int _x; int M() { _x = 0; return Peek(in _x); }")]
    [InlineData("private int _x; int M() { _x = 0; ref int r = ref _x; return r; }")]
    [InlineData("private int _x; void M() { _x = 1; X(); }")]
    [InlineData("private int _x; string M() { _x = 1; return nameof(_x); }")]
    [InlineData("private static int _x; static int M(int a) { _x = a; return _x; }")]
    [InlineData("private volatile int _x; int M(int a) { _x = a; return _x; }")]
    [InlineData("[NonSerialized] private int _x; int M(int a) { _x = a; return _x; }")]
    [InlineData("public int _x; int M(int a) { _x = a; return _x; }")]
    [InlineData("private Timer? _x; int M() { _x = new Timer(_ => { }); return _x.GetHashCode(); }")]
    [InlineData("private Action? _x; void M() { _x = () => { }; _x(); }")]
    [InlineData("private GCHandle _x; IntPtr M(object o) { _x = GCHandle.Alloc(o); return GCHandle.ToIntPtr(_x); }")]
    [InlineData("private MemoryStream? _x; long M() { _x = new MemoryStream(); return _x.Length; }")]
    public void Fields_whose_value_may_cross_calls_or_that_are_out_of_scope_are_not_reported(string members)
    {
        Assert.Empty(Run(Class(members)));
    }

    [Theory]
    [InlineData("record R { private int _x; int M(int a) { _x = a; return _x; } }")]
    [InlineData("struct S { private int _x; int M(int a) { _x = a; return _x; } }")]
    [InlineData("[System.Serializable] class S { private int _x; int M(int a) { _x = a; return _x; } }")]
    [InlineData("[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)] class S { private int _x; int M(int a) { _x = a; return _x; } }")]
    [InlineData("[System.Diagnostics.DebuggerDisplay(\"{_x}\")] class S { private int _x; int M(int a) { _x = a; return _x; } }")]
    [InlineData("class Outer { private int _x; class Inner { int M(Outer o, int a) { o._x = a; return o._x; } } int M(int a) { _x = a; return _x; } }")]
    public void Types_whose_fields_something_else_reads_are_not_reported(string source)
    {
        Assert.Empty(Run(source));
    }

    [Fact]
    public void An_entity_type_is_not_reported()
    {
        var source = $$"""
            {{EfStubs}}

            class Order { private int _x; int M(int a) { _x = a; return _x; } }

            class Shop : Microsoft.EntityFrameworkCore.DbContext { public Microsoft.EntityFrameworkCore.DbSet<Order> Orders { get; set; } = new(); }
            """;

        Assert.Empty(Run(source));
    }

    [Fact]
    public void A_debugger_display_naming_another_field_does_not_keep_it()
    {
        const string source = "[System.Diagnostics.DebuggerDisplay(\"{_xy}\")] class S { private int _xy = 1; private int _x; int M(int a) { _x = a; return _x + _xy; } }";

        var findings = Run(source);

        AssertAtDeclaration(source, findings, "Every use is a local in `M`.");
    }

    [Theory]
    [InlineData("Counter.razor.cs")]
    [InlineData("Index.cshtml.cs")]
    public void A_type_with_a_part_beside_markup_is_not_reported(string path)
    {
        Assert.Empty(Run(Class("private int _x; int M(int a) { _x = a; return _x; }"), path: path));
    }

    [Fact]
    public void A_generated_file_is_skipped()
    {
        Assert.Empty(Run($"// <auto-generated/>\n{Class("private int _x; int M(int a) { _x = a; return _x; }")}"));
    }

    [Fact]
    public void A_test_file_is_included()
    {
        Assert.Single(Run(Class("private int _x; int M(int a) { _x = a; return _x; }"), path: "tests/App.Tests/CTests.cs"));
    }

    // The one Finding: the message with the detail after it, on the field's identifier (its first occurrence).
    private static void AssertAtDeclaration(string source, IReadOnlyList<Finding> findings, string detail)
    {
        var finding = Assert.Single(findings);
        var at = Regex.Match(source, $@"\b{Field}\b").Index;
        Assert.Equal($"{MatchFixtures.Message} {detail}", finding.Message);
        Assert.Equal(source[..at].Count(c => c == '\n') + 1, finding.Line);
        Assert.Equal(at - source.LastIndexOf('\n', at), finding.Column);
    }

    private static string Class(string members) => $$"""
        #nullable enable
        using System;
        using System.Collections.Generic;
        using System.IO;
        using System.Linq;
        using System.Runtime.InteropServices;
        using System.Text;
        using System.Threading;
        using System.Threading.Tasks;

        class C
        {
            {{members}}

            void X() { }

            static void Use(int value) { }

            static void Register(C c) { }

            static void Touch(ref int value) { }

            static int Peek(in int value) => value;
        }

        class Holder
        {
            public Holder(C c) { }
        }
        """;

    private static IReadOnlyList<Finding> Run(string source, string path = "Repo.cs", IReadOnlyList<string>? otherFiles = null)
    {
        var ctx = MatchFixtures.Context(source, path: path, otherFiles: otherFiles);
        FieldUsedAsLocalPattern.Apply(ctx, MatchFixtures.Id);
        return ctx.Findings;
    }
}
