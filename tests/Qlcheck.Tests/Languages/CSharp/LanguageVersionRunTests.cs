using Qlcheck.Languages;
using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

// End to end through CSharpLanguage: each project's files are parsed with its own language version (plan 33), and
// walk rows see its target frameworks (plan 24a).
public sealed class LanguageVersionRunTests : IDisposable
{
    private const string Dereference = "null-dereference";

    private const string UnreadField = "unread-private-field";

    private const string PublicField = "no-public-field";

    private const string FieldLocal = """
        class C
        {
            private int _size;

            public int Size
            {
                get
                {
                    var field = _size;
                    return field;
                }
            }

            public int Length(string? s) => s.Length;
        }
        """;

    private const string FieldMember = """
        class C
        {
            private readonly int field = 3;

            public int Value => field;
        }
        """;

    private readonly DirectoryInfo _dir = Directory.CreateTempSubdirectory("qlcheck_langversion_");

    public void Dispose() => _dir.Delete(recursive: true);

    [Fact]
    public void A_local_named_field_in_a_csharp_13_accessor_leaves_the_file_judged()
    {
        Project("net9.0");

        Assert.Contains(Run(FieldLocal, Dereference), finding => finding.Check == Dereference);
    }

    [Fact]
    public void A_member_named_field_is_read_by_an_accessor_in_csharp_13()
    {
        Project("net9.0");

        Assert.Empty(Run(FieldMember, UnreadField));
    }

    [Fact]
    public void A_member_named_field_is_not_read_by_an_accessor_in_csharp_14()
    {
        Project("net10.0");

        Assert.Single(Run(FieldMember, UnreadField));
    }

    [Fact]
    public void A_csharp_12_project_with_implicit_usings_compiles()
    {
        Project("net8.0", "<ImplicitUsings>enable</ImplicitUsings>");

        Assert.Single(Run("class C { int M(string? s) => s.Length; List<int> L = []; }", Dereference));
    }

    [Fact]
    public void A_file_outside_any_project_is_parsed_as_csharp_14()
    {
        Assert.Single(Run(FieldMember, UnreadField));
    }

    [Fact]
    public void Code_under_if_debug_is_inspected_in_a_project()
    {
        Project("net10.0");

        Assert.Single(Run("class C\n{\n#if DEBUG\n    public int Field;\n#endif\n}\n", PublicField));
    }

    [Theory]
    [InlineData("net10.0", 4)]
    [InlineData("netstandard2.0", 6)]
    public void The_active_branch_follows_the_framework(string tfm, int line)
    {
        Project(tfm);
        const string source = "class C\n{\n#if NET10_0_OR_GREATER\n    public int Modern;\n#else\n    public int Legacy;\n#endif\n}\n";

        Assert.Equal(line, Assert.Single(Run(source, PublicField)).Line);
    }

    [Fact]
    public void A_file_outside_any_project_defines_no_symbols()
    {
        Assert.Empty(Run("class C\n{\n#if DEBUG\n    public int Field;\n#endif\n}\n", PublicField));
    }

    [Theory]
    [InlineData("net8.0", 1)]
    [InlineData("net48", 0)]
    public void The_project_target_frameworks_reach_the_walk_rows(string tfm, int expected)
    {
        Project(tfm);

        Assert.Equal(expected, Run("class C { object M() => new System.DateTime(1970, 1, 1); }", "use-unix-epoch").Count);
    }

    [Theory]
    [InlineData("netstandard2.0", 0)]
    [InlineData("net8.0", 1)]
    public void The_project_language_version_reaches_the_walk_rows(string tfm, int expected)
    {
        Project(tfm);
        const string source = "class C { int M(int x) { switch (x) { case 1: return 10; default: return 0; } } }";

        Assert.Equal(expected, Run(source, "switch-pattern").Count);
    }

    private void Project(string tfm, string extra = "")
    {
        File.WriteAllText(
            Path.Combine(_dir.FullName, "Sample.csproj"),
            $"<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>{tfm}</TargetFramework><Nullable>enable</Nullable>{extra}</PropertyGroup></Project>");
    }

    private IReadOnlyList<Finding> Run(string source, string id)
    {
        var fullPath = Path.Combine(_dir.FullName, "Repo.cs");
        var loaded = new SourceScan.LoadedSource(fullPath, new SourceFile("Repo.cs", source));
        var checks = CheckCatalog.Checks.Where(check => check.Id == id).ToList();
        return new CSharpLanguage().Execute([loaded], checks, RunInputs.None).Findings;
    }
}
