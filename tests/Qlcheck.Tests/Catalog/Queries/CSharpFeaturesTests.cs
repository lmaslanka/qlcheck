using Microsoft.CodeAnalysis;
using Qlcheck.Languages.CSharp.Catalog;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Tests;

// Whether every target of the project compiles a C# feature a row suggests (plan 36, D2 and D7).
public sealed class CSharpFeaturesTests
{
    private const string Plain = "class C { }";

    private const string Latest = "latest";

    private const string DeclaresIsExternalInit = MatchFixtures.IsExternalInitSource + " class C { }";

    [Theory]
    [InlineData("8", false)]
    [InlineData("9", true)]
    public void NotPattern_needs_csharp_9(string langVersion, bool allowed)
    {
        Assert.Equal(allowed, CSharpFeatures.Allow(Context(Plain, "net8.0", langVersion), CSharpFeatures.NotPattern));
    }

    [Fact]
    public void InitAccessor_is_denied_on_netstandard_2_0_with_the_latest_language()
    {
        Assert.False(CSharpFeatures.Allow(Context(Plain, "netstandard2.0", Latest), CSharpFeatures.InitAccessor));
    }

    [Fact]
    public void InitAccessor_is_allowed_where_the_source_declares_IsExternalInit()
    {
        Assert.True(CSharpFeatures.Allow(Context(DeclaresIsExternalInit, "netstandard2.0", Latest), CSharpFeatures.InitAccessor));
    }

    [Fact]
    public void InitAccessor_is_allowed_on_net5()
    {
        Assert.True(CSharpFeatures.Allow(Context(Plain, "net5.0"), CSharpFeatures.InitAccessor));
    }

    [Fact]
    public void InitAccessor_needs_the_version_even_with_the_type_declared()
    {
        Assert.False(CSharpFeatures.Allow(Context(DeclaresIsExternalInit, "netstandard2.0"), CSharpFeatures.InitAccessor));
    }

    [Fact]
    public void RequiredMembers_is_denied_on_net6_with_csharp_11()
    {
        Assert.False(CSharpFeatures.Allow(Context(Plain, "net6.0", "11"), CSharpFeatures.RequiredMembers));
    }

    // .NET Framework has neither support type (plan 40: the index says so rather than a constant).
    [Fact]
    public void InitAccessor_and_RequiredMembers_are_denied_on_net48_with_the_latest_language()
    {
        var plain = Context(Plain, "net48", Latest);

        Assert.False(CSharpFeatures.Allow(plain, CSharpFeatures.InitAccessor));
        Assert.False(CSharpFeatures.Allow(plain, CSharpFeatures.RequiredMembers));
        Assert.True(CSharpFeatures.Allow(Context(DeclaresIsExternalInit, plain.TargetFrameworks[0], Latest), CSharpFeatures.InitAccessor));
    }

    [Fact]
    public void RequiredMembers_is_allowed_on_net7()
    {
        Assert.True(CSharpFeatures.Allow(Context(Plain, "net7.0"), CSharpFeatures.RequiredMembers));
    }

    [Fact]
    public void Everything_is_allowed_for_a_file_outside_any_project()
    {
        var ctx = MatchFixtures.Context(Plain);
        CSharpFeature[] features =
        [
            CSharpFeatures.SwitchExpression,
            CSharpFeatures.RecursivePattern,
            CSharpFeatures.NullCoalescingAssignment,
            CSharpFeatures.NullableReferenceTypes,
            CSharpFeatures.NotPattern,
            CSharpFeatures.Records,
            CSharpFeatures.InitAccessor,
            CSharpFeatures.RequiredMembers,
            CSharpFeatures.CollectionExpression,
        ];

        Assert.All(features, feature => Assert.True(CSharpFeatures.Allow(ctx, feature)));
    }

    [Fact]
    public void A_compilation_context_asks_its_project()
    {
        var compilation = CSharpCompilations.Create("features", [CSharpTrees.Parse(new SourceFile("A.cs", Plain))]);
        var messages = new Dictionary<string, string>();
        var net6 = MatchFixtures.Project("net6.0");

        Assert.True(CSharpFeatures.Allow(new CompilationContext(compilation, new HashSet<SyntaxTree>(), messages), CSharpFeatures.RequiredMembers));
        Assert.False(CSharpFeatures.Allow(new CompilationContext(compilation, new HashSet<SyntaxTree>(), messages, project: net6), CSharpFeatures.RequiredMembers));
    }

    private static WalkContext Context(string source, string tfm, string? langVersion = null) =>
        MatchFixtures.Context(source, targetFrameworks: [tfm], properties: MatchFixtures.Properties(langVersion));
}
