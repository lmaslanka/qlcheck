using Microsoft.CodeAnalysis;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Tests;

public sealed class MemberReferencesTests
{
    [Theory]
    [InlineData("_f = 1;", "Write")]
    [InlineData("this._f = 1;", "Write")]
    [InlineData("Use(_f);", "Read")]
    [InlineData("Set(out _f);", "Out")]
    [InlineData("Bump(ref _f);", "Ref")]
    [InlineData("_f++;", "StatementUpdate")]
    [InlineData("_f += 2;", "StatementUpdate")]
    [InlineData("Use(_f++);", "ExpressionUpdate")]
    [InlineData("Use(_f += 2);", "ExpressionUpdate")]
    [InlineData("_ = new C { _f = 3 };", "Write")]
    [InlineData("(_f, var b) = (1, 2);", "Deconstruction")]
    [InlineData("Use(nameof(_f));", "NameOf")]
    public void Of_classifies_each_reference(string statement, string kind)
    {
        var references = References($$"""
            partial class C
            {
                int _f;

                void M()
                {
                    {{statement}}
                }

                static void Use(object o) { }

                static void Set(out int x) => x = 0;

                static void Bump(ref int x) => x++;
            }
            """);

        Assert.Equal(kind, Assert.Single(references).Kind.ToString());
    }

    [Fact]
    public void Of_reads_every_part_of_the_type()
    {
        var references = References("partial class C { int _f; void A() => _f = 1; }", "partial class C { int B() => _f; class Inner { int D(C c) => c._f; } }");

        Assert.Equal(["Write", "Read", "Read"], references.Select(reference => reference.Kind.ToString()));
    }

    [Fact]
    public void Of_ignores_other_members_of_the_same_name()
    {
        var references = References("partial class C { int _f; void A(D d) => d._f = 1; } class D { public int _f; }");

        Assert.Empty(references);
    }

    private static IReadOnlyList<MemberReference> References(params string[] sources)
    {
        var trees = sources.Select((source, i) => CSharpTrees.Parse(new SourceFile($"Part{i}.cs", source))).ToList();
        var compilation = CSharpCompilations.Create("fixture", trees);
        var field = compilation.GetTypeByMetadataName("C")!.GetMembers("_f").Single();
        return MemberReferences.Of(field, compilation).ToList();
    }
}
