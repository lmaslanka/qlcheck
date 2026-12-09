using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Tests;

public sealed class LibraryCodeTests
{
    private const string Plain = "public class Library { }";

    [Fact]
    public void A_library_compilation_with_no_entry_point_is_library_code()
    {
        Assert.True(LibraryCode.Is(Compile(Plain)));
    }

    [Theory]
    [InlineData("System.Console.WriteLine();")]
    [InlineData("class Program { static void Main() { } }")]
    [InlineData("namespace App { static class Program { static int Main(string[] args) => 0; } }")]
    public void A_compilation_with_top_level_statements_or_a_static_main_is_not(string source)
    {
        Assert.False(LibraryCode.Is(Compile(Plain, source)));
    }

    [Fact]
    public void An_instance_main_does_not_make_an_app()
    {
        Assert.True(LibraryCode.Is(Compile(Plain, "class Runner { void Main() { } }")));
    }

    [Fact]
    public void A_console_output_kind_is_not_library_code()
    {
        var compilation = Compile(Plain);

        Assert.False(LibraryCode.Is(compilation.WithOptions(compilation.Options.WithOutputKind(OutputKind.ConsoleApplication))));
    }

    [Theory]
    [InlineData("xunit.core")]
    [InlineData("nunit.framework")]
    [InlineData("TUnit.Core")]
    public void A_compilation_that_references_a_test_framework_is_not_library_code(string framework)
    {
        var compilation = Compile(Plain);
        var stub = CSharpCompilation.Create(framework, [CSharpSyntaxTree.ParseText(Plain)], compilation.References, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        using var image = new MemoryStream();
        Assert.True(stub.Emit(image).Success);

        Assert.False(LibraryCode.Is(compilation.AddReferences(MetadataReference.CreateFromImage(image.ToArray()))));
    }

    private static Compilation Compile(params string[] sources) =>
        CSharpCompilations.Create("library", sources.Select((source, i) => CSharpTrees.Parse(new SourceFile($"File{i}.cs", source))));
}
