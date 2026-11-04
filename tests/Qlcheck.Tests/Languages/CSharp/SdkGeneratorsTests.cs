using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Qlcheck.Tests;

public sealed class SdkGeneratorsTests
{
    private const string RegexGenerator = "System.Text.RegularExpressions.Generator";

    private const string JsonGenerator = "System.Text.Json.SourceGeneration";

    private const string LoggingGenerator = "Microsoft.Extensions.Logging.Generators";

    private const string RequestDelegateGenerator = "Microsoft.AspNetCore.Http.RequestDelegateGenerator";

    private const string BindingGenerator = "Microsoft.Extensions.Configuration.Binder.SourceGeneration";

    private const string WebSdk = "Microsoft.NET.Sdk.Web";

    private const string LibrarySdk = "Microsoft.NET.Sdk";

    private const string EnableRequestDelegate = "EnableRequestDelegateGenerator";

    private const string PublishAot = "PublishAot";

    private const string On = "true";

    [Fact]
    public void Every_compilation_gets_the_netcore_generators()
    {
        var names = Assemblies(SdkGenerators.For(null));

        Assert.Contains(RegexGenerator, names);
        Assert.Contains(JsonGenerator, names);
        Assert.DoesNotContain(LoggingGenerator, names);
    }

    [AspNetPackFact]
    public void An_aspnetcore_project_also_gets_the_aspnetcore_generators()
    {
        var names = Assemblies(SdkGenerators.For(Settings(WebSdk)));

        Assert.Contains(RegexGenerator, names);
        Assert.Contains(LoggingGenerator, names);
    }

    [Fact]
    public void A_library_project_gets_no_aspnetcore_generators()
    {
        Assert.DoesNotContain(LoggingGenerator, Assemblies(SdkGenerators.For(Settings(LibrarySdk))));
    }

    [AspNetPackFact]
    public void The_opt_in_generators_are_off_by_default()
    {
        var names = Assemblies(SdkGenerators.For(Settings(WebSdk)));

        Assert.DoesNotContain(RequestDelegateGenerator, names);
        Assert.DoesNotContain(BindingGenerator, names);
    }

    [AspNetPackFact]
    public void An_opt_in_generator_runs_when_its_property_is_true()
    {
        var names = Assemblies(SdkGenerators.For(Settings(WebSdk, (EnableRequestDelegate, On))));

        Assert.Contains(RequestDelegateGenerator, names);
        Assert.DoesNotContain(BindingGenerator, names);
    }

    [AspNetPackFact]
    public void Publishing_trimmed_or_aot_turns_on_the_opt_in_generators_whose_property_is_unset()
    {
        var aot = Assemblies(SdkGenerators.For(Settings(WebSdk, (PublishAot, On), (EnableRequestDelegate, "false"))));
        var trimmed = Assemblies(SdkGenerators.For(Settings(WebSdk, ("PublishTrimmed", On))));

        Assert.DoesNotContain(RequestDelegateGenerator, aot);
        Assert.Contains(BindingGenerator, aot);
        Assert.Contains(RequestDelegateGenerator, trimmed);
        Assert.Contains(BindingGenerator, trimmed);
    }

    [AspNetPackFact]
    public void No_analyzer_is_returned()
    {
        var generators = SdkGenerators.For(Settings(WebSdk, (PublishAot, On)));

        Assert.All(generators, generator => Assert.False(typeof(DiagnosticAnalyzer).IsAssignableFrom(generator.GetGeneratorType())));
        Assert.DoesNotContain("Microsoft.AspNetCore.App.Analyzers", Assemblies(generators));
    }

    [Fact]
    public void A_missing_pack_has_no_generators()
    {
        Assert.Empty(SdkGenerators.InPack(Path.Combine(AppContext.BaseDirectory, "qlcheck_no_such_pack")));
        Assert.Empty(SdkGenerators.InPack(null));
    }

    private static List<string?> Assemblies(IEnumerable<ISourceGenerator> generators) =>
        generators.Select(generator => generator.GetGeneratorType().Assembly.GetName().Name).ToList();

    private static ProjectSettings Settings(string sdk, params (string Name, string Value)[] properties) =>
        new(sdk, NullableContextOptions.Enable, OutputKind.DynamicallyLinkedLibrary, [], ImplicitUsings: false, [], [])
        {
            Properties = properties.ToDictionary(property => property.Name, property => property.Value, StringComparer.OrdinalIgnoreCase),
        };
}
