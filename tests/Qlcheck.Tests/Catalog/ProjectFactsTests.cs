using Microsoft.CodeAnalysis.CSharp;
using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

// The C# version a row's advice must compile with (plan 36, D3 and D4): the oldest any target of the project builds
// with.
public sealed class ProjectFactsTests
{
    [Theory]
    [InlineData("netstandard2.0", LanguageVersion.CSharp7_3)]
    [InlineData("net48", LanguageVersion.CSharp7_3)]
    [InlineData("monoandroid10", LanguageVersion.CSharp7_3)]
    [InlineData("netstandard2.1", LanguageVersion.CSharp8)]
    [InlineData("net8.0", LanguageVersion.CSharp12)]
    [InlineData("netstandard2.0;net8.0", LanguageVersion.CSharp7_3)]
    [InlineData("net10.0;net8.0", LanguageVersion.CSharp12)]
    public void LanguageVersion_is_the_lowest_default_over_the_targets(string tfms, LanguageVersion expected)
    {
        Assert.Equal(expected, Facts(tfms).LanguageVersion);
    }

    [Theory]
    [InlineData("12", LanguageVersion.CSharp12)]
    [InlineData("latest", LanguageVersion.CSharp14)]
    [InlineData("default", LanguageVersion.CSharp14)]
    [InlineData("bogus", LanguageVersion.CSharp14)]
    [InlineData("preview", LanguageVersion.Preview)]
    public void An_explicit_lang_version_applies_to_every_target(string value, LanguageVersion expected)
    {
        Assert.Equal(expected, Facts("netstandard2.0", value).LanguageVersion);
    }

    [Fact]
    public void LanguageVersion_is_the_latest_with_no_target_framework()
    {
        Assert.Equal(LanguageVersion.CSharp14, ProjectFacts.None.LanguageVersion);
        Assert.Equal(LanguageVersion.CSharp14, Facts(string.Empty).LanguageVersion);
    }

    private static ProjectFacts Facts(string tfms, string? langVersion = null) => MatchFixtures.Project(tfms, langVersion);
}
