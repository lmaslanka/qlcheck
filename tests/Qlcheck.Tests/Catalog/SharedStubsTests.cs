using Microsoft.CodeAnalysis;

namespace Qlcheck.Tests;

// The shared stub sources compile alone and together: the match harness never looks at compile errors, and some rows
// return nothing on a file with errors, so a duplicate type would let a "not reported" test pass for the wrong reason.
public sealed class SharedStubsTests
{
    public static TheoryData<string> Stubs => new()
    {
        AspNetCoreStubs.Source,
        EfCoreStubs.Source,
        JsonNetStubs.Source,
        LoggingStubs.Source,
        OptionsStubs.Source,
    };

    [Theory]
    [MemberData(nameof(Stubs))]
    public void Each_stub_compiles_alone(string source)
    {
        Assert.Empty(Errors(source));
    }

    // AspNetCoreStubs already holds OptionsStubs, so OptionsStubs is not listed again.
    [Fact]
    public void The_stubs_compile_together()
    {
        Assert.Empty(Errors(AspNetCoreStubs.Source, EfCoreStubs.Source, JsonNetStubs.Source, LoggingStubs.Source));
    }

    [Fact]
    public void The_asp_net_core_stub_carries_the_options_stub()
    {
        const string Startup = """
            using Microsoft.Extensions.DependencyInjection;

            class Smtp
            {
            }

            class Startup
            {
                void Configure(IServiceCollection services) => services.AddOptions<Smtp>().ValidateOnStart();
            }
            """;

        Assert.Empty(Errors(AspNetCoreStubs.Source, Startup));
    }

    private static IEnumerable<string> Errors(params string[] sources)
    {
        var trees = sources.Select((source, i) => CSharpTrees.Parse(new SourceFile($"Stub{i}.cs", source)));
        return CSharpCompilations.Create("stubs", [.. trees])
            .GetDiagnostics()
            .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
            .Select(diagnostic => diagnostic.ToString());
    }
}
