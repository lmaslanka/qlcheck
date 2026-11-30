using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class OptionsValidateOnStartPatternTests
{
    [Theory]
    [InlineData("services.AddOptions<Smtp>().Validate(o => o.Port > 0);", "services.AddOptions<Smtp>().Validate(o => o.Port > 0).ValidateOnStart()")]
    [InlineData("services.AddOptions<Smtp>().Configure(o => o.Port = 25).ValidateDataAnnotations();", "services.AddOptions<Smtp>().Configure(o => o.Port = 25).ValidateDataAnnotations().ValidateOnStart()")]
    [InlineData("services.AddOptions<Smtp>().ValidateFluently();", "services.AddOptions<Smtp>().ValidateFluently().ValidateOnStart()")]
    public void Apply_reports_validation_without_validate_on_start_with_a_replacement(string statements, string replacement)
    {
        var finding = Assert.Single(Run(statements));
        Assert.Equal(replacement, finding.Replacement);
    }

    [Fact]
    public void Apply_reports_a_builder_validated_through_a_local_without_a_replacement()
    {
        var finding = Assert.Single(Run("var builder = services.AddOptions<Smtp>(); builder.ValidateDataAnnotations();"));
        Assert.Null(finding.Replacement);
    }

    [Theory]
    [InlineData("services.AddOptions<Smtp>().ValidateDataAnnotations().ValidateOnStart();")]
    [InlineData("services.AddOptions<Smtp>().ValidateOnStart().Validate(o => o.Port > 0);")]
    [InlineData("var builder = services.AddOptions<Smtp>().ValidateDataAnnotations(); builder.ValidateOnStart();")]
    [InlineData("services.AddOptionsWithValidateOnStart<Smtp>().ValidateDataAnnotations();")]
    [InlineData("services.AddOptions<Smtp>().Configure(o => o.Port = 25);")]
    [InlineData("services.AddOptions<Smtp>();")]
    public void Apply_ignores_options_validated_on_start_or_not_validated(string statements)
    {
        Assert.Empty(Run(statements));
    }

    [Fact]
    public void Apply_ignores_test_files()
    {
        Assert.Empty(Run("services.AddOptions<Smtp>().Validate(o => o.Port > 0);", "StartupTests.cs"));
    }

    private static IReadOnlyList<Finding> Run(string statements, string path = "Repo.cs")
    {
        var ctx = MatchFixtures.Context(
            $$"""
            using Microsoft.Extensions.DependencyInjection;
            using Microsoft.Extensions.Options;

            {{OptionsStubs.Source}}

            class Smtp
            {
                public int Port { get; set; }
            }

            static class FluentOptions
            {
                public static OptionsBuilder<T> ValidateFluently<T>(this OptionsBuilder<T> builder)
                    where T : class => builder;
            }

            class Startup
            {
                void Configure(IServiceCollection services)
                {
                    {{statements}}
                }
            }
            """,
            path: path);
        OptionsValidateOnStartPattern.Apply(ctx, MatchFixtures.Id);
        return ctx.Findings;
    }
}
