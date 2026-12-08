using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Tests;

public sealed class DataTypesTests
{
    [Theory]
    [InlineData("public record Widget(string Name) { public void Print() { } }")]
    [InlineData("public class Widget { public const int Max = 3; public Widget() { Tags = new(); } public System.Collections.Generic.List<string> Tags { get; set; } public class Part { } }")]
    [InlineData("public interface Widget { string Name { get; set; } }")]
    [InlineData("public struct Widget { public int Size { get; init; } }")]
    public void IsData_is_true_for_records_and_types_of_only_auto_properties(string source)
    {
        Assert.True(DataTypes.IsData(Widget(source)));
    }

    [Theory]
    [InlineData("public class Widget { public string Name { get; set; } = \"\"; public void Print() { } }")]
    [InlineData("public class Widget { private int _size; public int Size { get; set; } }")]
    [InlineData("public class Widget { private int _size; public int Size { get => _size; set => _size = value; } }")]
    [InlineData("public class Widget { public event System.Action? Changed; }")]
    [InlineData("public class Widget { public int this[int i] => i; }")]
    public void IsData_is_false_for_a_member_with_behaviour(string source)
    {
        Assert.False(DataTypes.IsData(Widget(source)));
    }

    [Fact]
    public void IsData_reads_every_partial_declaration()
    {
        Assert.False(DataTypes.IsData(Widget("public partial class Widget { public int Size { get; set; } }", "public partial class Widget { public void Grow() { } }")));
    }

    private static Microsoft.CodeAnalysis.INamedTypeSymbol Widget(params string[] sources)
    {
        var trees = sources.Select((source, i) => CSharpTrees.Parse(new SourceFile($"Part{i}.cs", source))).ToList();
        return CSharpCompilations.Create("fixture", trees).GetTypeByMetadataName("Widget")!;
    }
}
