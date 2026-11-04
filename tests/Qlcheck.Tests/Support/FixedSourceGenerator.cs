using Microsoft.CodeAnalysis;

namespace Qlcheck.Tests;

// A source generator that adds one fixed file, standing in for an SDK generator's output.
internal sealed class FixedSourceGenerator(string hintName, string source) : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context) =>
        context.RegisterPostInitializationOutput(output => output.AddSource(hintName, source));
}
