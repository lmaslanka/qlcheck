using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Tests;

public sealed class TargetFrameworksTests
{
    // .NET Core 2.1 and .NET Standard 2.1; .NET Core 3.0; .NET 6.
    private static readonly ApiAvailability NetCore21 = new(TargetFramework.NetStandard21.Version, TargetFramework.NetStandard21.Version);

    private static readonly ApiAvailability NetCore30 = new(Version.Parse("3.0"), null);

    private static readonly ApiAvailability Net6 = new(Version.Parse("6.0"), null);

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
            (TargetFrameworks.Allow(targets, NetCore21), TargetFrameworks.Allow(targets, NetCore30), TargetFrameworks.Allow(targets, Net6)));
    }

    [Theory]
    [InlineData("net48", true, false)]
    [InlineData("netstandard2.0;net8.0", false, false)]
    [InlineData("netstandard2.1", false, true)]
    [InlineData("netcoreapp3.0", true, true)]
    [InlineData("net8.0;net48", true, false)]
    [InlineData("", true, true)]
    public void Allow_by_symbol_asks_the_index_for_every_target(string tfms, bool tls13, bool readAllTextAsync)
    {
        var ctx = FrameworkApisTests.Context(tfms.Split(';', StringSplitOptions.RemoveEmptyEntries));

        Assert.Equal(
            (tls13, readAllTextAsync),
            (TargetFrameworks.Allow(ctx, FrameworkApisTests.Bound(ctx, "SslProtocols.Tls13")), TargetFrameworks.Allow(ctx, FrameworkApisTests.Bound(ctx, "File.ReadAllTextAsync(path, token)"))));
    }

    [Theory]
    [InlineData("net48")]
    [InlineData("net462")]
    [InlineData("netstandard2.0")]
    [InlineData("netcoreapp2.0")]
    [InlineData("net10.0")]
    public void Allow_by_symbol_allows_a_baseline_member_on_every_target(string tfm)
    {
        var ctx = FrameworkApisTests.Context([tfm]);

        Assert.True(TargetFrameworks.Allow(ctx, FrameworkApisTests.Bound(ctx, "File.ReadAllText(path)")));
        Assert.True(TargetFrameworks.Allow(ctx, "M:System.IO.File.ReadAllText(System.String)~System.String"));
    }

    [Theory]
    [InlineData("net48", true)]
    [InlineData("net472", false)]
    [InlineData("netstandard2.1", false)]
    [InlineData("netcoreapp3.0", true)]
    [InlineData("monoandroid10", false)]
    public void Allow_by_documentation_id_asks_the_index(string tfm, bool allowed)
    {
        Assert.Equal(allowed, TargetFrameworks.Allow(FrameworkApisTests.Context([tfm]), "F:System.Security.Authentication.SslProtocols.Tls13"));
    }

    [Theory]
    [InlineData("net48", "4.8", true)]
    [InlineData("net481", "4.8", true)]
    [InlineData("net472", "4.8", false)]
    [InlineData("net472", "4.7.2", true)]
    [InlineData("net47", "4.7.1", false)]
    [InlineData("net48", null, false)]
    public void Has_reads_the_net_framework_version(string tfm, string? netFramework, bool has)
    {
        var api = new ApiAvailability(Version.Parse("3.0"), null, netFramework is null ? null : Version.Parse(netFramework));

        Assert.Equal(has, TargetFramework.Parse(tfm) is { } framework && api.Has(framework));
    }

    [Fact]
    public void A_walk_context_carries_the_target_frameworks()
    {
        Assert.Equal(["net48"], MatchFixtures.Context("class C { }", targetFrameworks: ["net48"]).TargetFrameworks);
        Assert.Empty(MatchFixtures.Context("class C { }").TargetFrameworks);
    }
}
