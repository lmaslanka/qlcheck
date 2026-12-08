using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Tests;

public sealed class TargetFrameworksTests
{
    [Theory]
    [InlineData("net48", "NetFramework", "4.8")]
    [InlineData("net472", "NetFramework", "4.7.2")]
    [InlineData("netstandard2.0", "NetStandard", "2.0")]
    [InlineData("netcoreapp3.1", "NetCore", "3.1")]
    [InlineData("net6.0", "NetCore", "6.0")]
    [InlineData("net8.0-windows", "NetCore", "8.0")]
    [InlineData("NET10.0", "NetCore", "10.0")]
    public void Parse_reads_family_and_version(string tfm, string family, string version)
    {
        Assert.Equal(new TargetFramework(Enum.Parse<FrameworkFamily>(family), Version.Parse(version)), TargetFramework.Parse(tfm));
    }

    [Theory]
    [InlineData("net4.8")]
    [InlineData("monoandroid10")]
    [InlineData("netcoreapp")]
    public void Parse_gives_nothing_for_an_unknown_framework(string tfm)
    {
        Assert.Null(TargetFramework.Parse(tfm));
    }

    [Theory]
    [InlineData("net48", false, false, false)]
    [InlineData("netstandard2.0", false, false, false)]
    [InlineData("netstandard2.1", true, false, false)]
    [InlineData("netcoreapp2.1", true, false, false)]
    [InlineData("netcoreapp3.1", true, true, false)]
    [InlineData("net6.0", true, true, true)]
    [InlineData("net8.0;net48", false, false, false)]
    [InlineData("net6.0;net8.0", true, true, true)]
    [InlineData("", true, true, true)]
    [InlineData("monoandroid10", false, false, false)]
    public void Allow_asks_every_target(string tfms, bool netCore21, bool netCore30, bool net6)
    {
        var targets = tfms.Split(';', StringSplitOptions.RemoveEmptyEntries);

        Assert.Equal(
            (netCore21, netCore30, net6),
            (TargetFrameworks.Allow(targets, TargetFrameworks.NetCore21), TargetFrameworks.Allow(targets, TargetFrameworks.NetCore30), TargetFrameworks.Allow(targets, TargetFrameworks.Net6)));
    }

    [Fact]
    public void A_walk_context_carries_the_target_frameworks()
    {
        Assert.Equal(["net48"], MatchFixtures.Context("class C { }", targetFrameworks: ["net48"]).TargetFrameworks);
        Assert.Empty(MatchFixtures.Context("class C { }").TargetFrameworks);
    }
}
