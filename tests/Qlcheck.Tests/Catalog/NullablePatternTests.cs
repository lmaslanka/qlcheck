using Microsoft.CodeAnalysis;
using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class NullablePatternTests : IDisposable
{
    private const string Argument = "nullable-argument";

    private const string Return = "nullable-return";

    private const string Assignment = "nullable-assignment";

    private const string Uninitialized = "non-nullable-uninitialized";

    private const string Dereference = "null-dereference";

    private const string Enabled = "<PropertyGroup><Nullable>enable</Nullable></PropertyGroup>";

    private const string PassesNullable = "class C { int M(string? s) => N(s); int N(string t) => t.Length; }";

    private static readonly string[] Ids = [Argument, Return, Assignment, Uninitialized, Dereference];

    private readonly DirectoryInfo _dir = Directory.CreateTempSubdirectory("qlcheck_nullable_");

    public void Dispose() => _dir.Delete(recursive: true);

    [Theory]
    [InlineData(PassesNullable, Argument)]
    [InlineData("class C { string M(string? s) { return s; } }", Return)]
    [InlineData("class C { void M(string? s) { string t = s; } }", Assignment)]
    [InlineData("class C { string? f; void M() { string t = null; } }", Assignment)]
    [InlineData("class C { string Name; }", Uninitialized)]
    public void Each_compiler_warning_goes_to_its_row(string source, string id)
    {
        var finding = Assert.Single(Run(source));

        Assert.Equal(id, finding.Check);
    }

    [Fact]
    public void A_possibly_null_value_that_is_dereferenced_gives_null_dereference()
    {
        const string source = """
            class C
            {
                int M()
                {
                    string? s = System.Environment.GetEnvironmentVariable("X");
                    return s.Length;
                }
            }
            """;

        Assert.Equal(Dereference, Assert.Single(Run(source, Project(Enabled))).Check);
    }

    [Theory]
    [InlineData("class C { int M(string? s) { s?.Trim(); return s.Length; } }", 1)]
    [InlineData("class C { int M(System.Collections.Generic.List<int>? x) { if (x == null) { x = new(); return x.Count; } return 0; } }", 0)]
    [InlineData("class C { int M(string? s) { if (s == null) { return 0; } return s.Length; } }", 0)]
    public void Null_dereference_follows_the_compilers_flow_analysis(string source, int expected)
    {
        Assert.Equal(expected, Run(source).Count(finding => finding.Check == Dereference));
    }

    [Fact]
    public void The_message_ends_with_the_compiler_id_and_text()
    {
        var finding = Assert.Single(Run(PassesNullable));

        Assert.StartsWith(CheckCatalog.Messages[Argument], finding.Message, StringComparison.Ordinal);
        Assert.Matches(@" \(CS8604: Possible null reference argument for parameter 't' in .*\.\)$", finding.Message);
    }

    [Fact]
    public void Two_uninitialized_members_reported_at_one_constructor_give_one_finding_naming_both()
    {
        var finding = Assert.Single(Run("class C { string a; string b; public C() { } }"));

        Assert.Contains("'a'", finding.Message, StringComparison.Ordinal);
        Assert.Contains("'b'", finding.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("#nullable disable\nclass C { int M(string? s) => N(s); int N(string t) => t.Length; }")]
    [InlineData("class C { int M(string? s) =>\n#pragma warning disable CS8604\nN(s);\n#pragma warning restore CS8604\nint N(string t) => t.Length; }")]
    [InlineData("class C { Missing m; int M(string? s) => N(s); int N(string t) => t.Length; }")]
    [InlineData("partial class C { string Name; }")]
    public void Disabled_regions_suppressed_warnings_broken_trees_and_partial_types_give_nothing(string source)
    {
        Assert.Empty(Run(source));
    }

    [Fact]
    public void A_project_follows_its_nullable_setting()
    {
        Assert.Single(Run(PassesNullable, Project(Enabled)));
        Assert.Empty(Run(PassesNullable, Project("<PropertyGroup><Nullable>disable</Nullable></PropertyGroup>")));
    }

    [Fact]
    public void A_project_that_targets_only_unannotated_frameworks_gives_nothing()
    {
        const string body = "<PropertyGroup><Nullable>enable</Nullable><TargetFrameworks>netstandard2.0;net48</TargetFrameworks></PropertyGroup>";

        Assert.Empty(Run(PassesNullable, Project(body)));
    }

    [Fact]
    public void A_warning_in_a_context_tree_is_never_reported()
    {
        var csproj = Project(Enabled);
        var obj = Directory.CreateDirectory(Path.Combine(_dir.FullName, "obj/Debug/net10.0"));
        File.WriteAllText(Path.Combine(obj.FullName, "Sample.GlobalUsings.g.cs"), "global using System;\nclass Hidden { string Name; }\n");

        Assert.Empty(Run("class C { }", csproj));
    }

    [Fact]
    public void A_web_app_with_no_output_type_is_judged_in_its_top_level_program()
    {
        const string program = """
            string? name = System.Environment.GetEnvironmentVariable("NAME");
            System.Console.WriteLine(name.Length);
            """;

        var finding = Assert.Single(Run(program, Project(Enabled, "Microsoft.NET.Sdk.Web")));

        Assert.Equal(Dereference, finding.Check);
    }

    // `required` needs C# 11 and .NET 7 (plan 36, D7): below them CS8618's row offers the other two fixes, and the
    // compiler text loses its closing `required` sentence (plan 40, D8).
    [Fact]
    public void An_uninitialized_member_below_required_names_required_nowhere()
    {
        const string olderMessage = "Non-nullable fields and properties should be set before the constructor exits; initialize them or make them nullable.";

        var finding = Assert.Single(Run("class C { string a; public C() { } }", Project(Framework("net6.0"))));

        Assert.Equal(Uninitialized, finding.Check);
        Assert.Equal($"{olderMessage} (CS8618: Non-nullable field 'a' must contain a non-null value when exiting constructor.)", finding.Message);
        Assert.DoesNotContain("required", finding.Message, StringComparison.Ordinal);
        Assert.Equal(olderMessage, CheckCatalog.Messages[Uninitialized].Replace(", mark them `required`, or", " or", StringComparison.Ordinal));
    }

    [Fact]
    public void An_uninitialized_member_where_required_compiles_keeps_the_compiler_text()
    {
        var finding = Assert.Single(Run("class C { string a; public C() { } }", Project(Framework("net8.0"))));

        Assert.Equal(
            $"{CheckCatalog.Messages[Uninitialized]} (CS8618: Non-nullable field 'a' must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring the field as nullable.)",
            finding.Message);
    }

    // Roslyn 5.9's neutral resources: CS8618's message and title, for a field and for a property with a `field`
    // backing field. A Roslyn update that rewords them fails here.
    [Theory]
    [InlineData("WRN_UninitializedNonNullableField", "Non-nullable {0} '{1}' must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring the {0} as nullable.", "Non-nullable {0} '{1}' must contain a non-null value when exiting constructor.")]
    [InlineData("WRN_UninitializedNonNullableField_Title", "Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.", "Non-nullable field must contain a non-null value when exiting constructor.")]
    [InlineData("WRN_UninitializedNonNullableBackingField", "Non-nullable {0} '{1}' must contain a non-null value when exiting constructor. Consider adding the 'required' modifier, or declaring the {0} as nullable, or safely handling the case where 'field' is null in the 'get' accessor.", "Non-nullable {0} '{1}' must contain a non-null value when exiting constructor.")]
    [InlineData("WRN_UninitializedNonNullableBackingField_Title", "Non-nullable property must contain a non-null value when exiting constructor. Consider adding the 'required' modifier, or declaring the property as nullable, or safely handling the case where 'field' is null in the 'get' accessor.", "Non-nullable property must contain a non-null value when exiting constructor.")]
    public void The_required_sentence_is_cut_from_each_Roslyn_form(string resource, string text, string cut)
    {
        var resources = new System.Resources.ResourceManager("Microsoft.CodeAnalysis.CSharp.CSharpResources", typeof(Microsoft.CodeAnalysis.CSharp.CSharpCompilation).Assembly);

        Assert.Equal(text, resources.GetString(resource, System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(cut, NullablePattern.WithoutRequired(text));
    }

    [Fact]
    public void A_text_without_the_marker_keeps_plan_36s_sentence()
    {
        const string reworded = "Non-nullable field 'a' is null at the end of the constructor. Mark it required or nullable.";

        Assert.Null(NullablePattern.WithoutRequired(reworded));
        Assert.Equal(
            ("Non-nullable fields and properties should be set before the constructor exits; initialize them or make them nullable. The compiler text suggests `required`, which this project cannot use (C# 11 and .NET 7).", $"CS8618: {reworded}"),
            NullablePattern.BelowRequired([reworded]));
        Assert.Equal(
            ("Non-nullable fields and properties should be set before the constructor exits; initialize them or make them nullable.", "CS8618: Non-nullable field 'b' must contain a non-null value when exiting constructor."),
            NullablePattern.BelowRequired(["Non-nullable field 'b' must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring the field as nullable."]));
    }

    [Fact]
    public void The_other_nullable_rows_keep_their_message_below_csharp_11()
    {
        var finding = Assert.Single(Run(PassesNullable, Project(Framework("net6.0"))));

        Assert.StartsWith($"{CheckCatalog.Messages[Argument]} (CS8604: ", finding.Message, StringComparison.Ordinal);
    }

    private static string Framework(string tfm) =>
        $"<PropertyGroup><Nullable>enable</Nullable><TargetFramework>{tfm}</TargetFramework></PropertyGroup>";

    private string Project(string body, string sdk = "Microsoft.NET.Sdk")
    {
        var csproj = Path.Combine(_dir.FullName, "Sample.csproj");
        File.WriteAllText(csproj, $"<Project Sdk=\"{sdk}\">{body}</Project>");
        return csproj;
    }

    private IReadOnlyList<Finding> Run(string source, string? csproj = null)
    {
        var fullPath = Path.Combine(_dir.FullName, "Repo.cs");
        var file = new SourceFile("Repo.cs", source);
        var trees = new Dictionary<string, SyntaxTree> { [fullPath] = CSharpTrees.Parse(file) };
        var checks = CheckCatalog.Checks.Where(check => Ids.Contains(check.Id)).ToList();
        return CatalogRun.Execute([new SourceScan.LoadedSource(fullPath, file)], csproj, trees, checks);
    }
}
