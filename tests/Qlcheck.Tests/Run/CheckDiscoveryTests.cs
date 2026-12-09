using Qlcheck.Checks;
using Qlcheck.Languages;
using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public class CheckDiscoveryTests
{
    [Theory]
    [InlineData("magic-literal")]
    [InlineData("string-concat")]
    [InlineData("string-empty")]
    [InlineData("switch-pattern")]
    [InlineData("one-type-per-file")]
    [InlineData("unused-using")]
    public void Discovers_migrated_file_checks_as_enabled_catalog_rows(string id)
    {
        var check = Assert.Single(CheckDiscovery.All(), c => c.Id == id);

        var row = Assert.IsType<CatalogCheck>(check);
        Assert.True(row.EnabledByDefault);
    }

    [Fact]
    public void Discovers_coverage_as_a_catalog_row_off_by_default()
    {
        var check = Assert.Single(CheckDiscovery.All(), c => c.Id == CoverageCheck.CheckId);

        var row = Assert.IsType<CatalogCheck>(check);
        Assert.False(row.EnabledByDefault);
    }

    [Fact]
    public void Discovers_testable_clock_off_by_default()
    {
        var check = Assert.Single(CheckDiscovery.All(), c => c.Id == "testable-clock");

        Assert.False(check.EnabledByDefault);
    }

    [Fact]
    public void Discovers_configure_await_false_off_by_default()
    {
        var check = Assert.Single(CheckDiscovery.All(), c => c.Id == "configure-await-false");

        Assert.False(check.EnabledByDefault);
    }

    [Fact]
    public void Default_selection_skips_coverage()
    {
        Assert.True(CheckDiscovery.TrySelect([], [], out var checks, new StringWriter()));
        Assert.DoesNotContain(checks, check => check.Id == CoverageCheck.CheckId);
    }

    [Fact]
    public void All_collects_the_checks_of_every_language_in_id_order()
    {
        var checks = CheckDiscovery.All([new StubLanguage("b", "zeta", "alpha"), new StubLanguage("a", "mid")]);

        Assert.Equal(["alpha", "mid", "zeta"], checks.Select(check => check.Id));
    }

    [Fact]
    public void All_rejects_an_id_owned_by_two_languages()
    {
        var error = Assert.Throws<InvalidOperationException>(
            () => CheckDiscovery.All([new StubLanguage("a", "same"), new StubLanguage("b", "same")]));

        Assert.Contains("same", error.Message, StringComparison.Ordinal);
    }

    private sealed class StubLanguage(string id, params string[] checkIds) : ILanguage
    {
        public string Id => id;

        public IReadOnlyList<ICheck> Checks { get; } = checkIds.Select(checkId => (ICheck)new StubCheck(checkId, id)).ToList();

        public bool Matches(string path) => false;

        public RunResult Execute(IReadOnlyList<SourceScan.LoadedSource> files, IReadOnlyList<ICheck> checks, RunInputs inputs) => new([], []);
    }

    private sealed record StubCheck(string Id, string Language) : ICheck;
}
