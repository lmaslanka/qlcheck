using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class ApiDesignPatternsTests
{
    [Fact]
    public void InterfaceMethodCallable_reports_an_explicit_implementation_without_an_alternative()
    {
        var finding = Assert.Single(Run(ApiDesignPatterns.InterfaceMethodCallable, "public class Box : IWork { void IWork.Run() { } }"));

        Assert.EndsWith("Add a public or protected `Run` that derived types can call.", finding.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("public sealed class Box : IWork { void IWork.Run() { } }")]
    [InlineData("class Box : IWork { void IWork.Run() { } }")]
    [InlineData("public class Box : IHidden { void IHidden.Run() { } }")]
    [InlineData("public class Box : IWork { void IWork.Run() => Run(); protected void Run() { } }")]
    [InlineData("public class Base { public void Run() { } } public class Box : Base, IWork { void IWork.Run() { } }")]
    [InlineData("public struct Box : IWork { void IWork.Run() { } }")]
    [InlineData("public class Box : IWork { public void Run() { } }")]
    public void InterfaceMethodCallable_skips_sealed_hidden_and_covered_types(string types)
    {
        Assert.Empty(Run(ApiDesignPatterns.InterfaceMethodCallable, types));
    }

    [Fact]
    public void ExtensionOwnNamespace_reports_an_extension_of_a_class_in_its_namespace()
    {
        const string Source = """
            namespace Shop
            {
                public class Cart { }

                public static class CartExtensions
                {
                    public static int Size(this Cart cart) => 0;
                }
            }
            """;

        var finding = Assert.Single(Run(ApiDesignPatterns.ExtensionOwnNamespace, Source));

        Assert.EndsWith("Make it a member of `Cart`, or move it to another namespace.", finding.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("namespace Shop { public class Cart { } } namespace Shop.Extensions { public static class X { public static int Size(this Shop.Cart cart) => 0; } }")]
    [InlineData("namespace Shop { public interface ICart { } public static class X { public static int Size(this ICart cart) => 0; } }")]
    [InlineData("namespace Shop { public enum Kind { A } public static class X { public static int Size(this Kind kind) => 0; } }")]
    [InlineData("namespace Shop { public static class X { public static int Size(this List<int> items) => 0; } }")]
    public void ExtensionOwnNamespace_skips_other_namespaces_interfaces_enums_and_library_types(string source)
    {
        Assert.Empty(Run(ApiDesignPatterns.ExtensionOwnNamespace, source));
    }

    [Theory]
    [InlineData("public static readonly int[] Sizes = [1];")]
    [InlineData("public static readonly List<int> Sizes = [1];")]
    [InlineData("protected static readonly Dictionary<int, int> Sizes = new();")]
    [InlineData("public static readonly IList<int> Sizes = [1];")]
    public void PublicStaticMutable_reports_a_visible_readonly_mutable_collection(string member)
    {
        Assert.Single(Run(ApiDesignPatterns.PublicStaticMutable, $"public class Box {{ {member} }}"));
    }

    [Theory]
    [InlineData("public class Box { public static readonly IReadOnlyList<int> Sizes = [1]; }")]
    [InlineData("public class Box { public static readonly ImmutableArray<int> Sizes = [1]; }")]
    [InlineData("public class Box { public static readonly ReadOnlyCollection<int> Sizes = new([1]); }")]
    [InlineData("public class Box { public static readonly FrozenSet<int> Sizes = FrozenSet.Create(1); }")]
    [InlineData("public class Box { public static readonly string Name = \"a\"; }")]
    [InlineData("public class Box { private static readonly int[] Sizes = [1]; }")]
    [InlineData("class Box { public static readonly int[] Sizes = [1]; }")]
    [InlineData("public class Box { public readonly int[] Sizes = [1]; }")]
    [InlineData("public class Box { public static int[] Sizes = [1]; }")]
    public void PublicStaticMutable_skips_read_only_hidden_and_non_static_fields(string types)
    {
        Assert.Empty(Run(ApiDesignPatterns.PublicStaticMutable, types));
    }

    private static IReadOnlyList<Finding> Run(Action<WalkContext, string> apply, string types)
    {
        var ctx = MatchFixtures.Context($$"""
            using System.Collections.Frozen;
            using System.Collections.Generic;
            using System.Collections.Immutable;
            using System.Collections.ObjectModel;

            public interface IWork
            {
                void Run();
            }

            interface IHidden
            {
                void Run();
            }

            {{types}}
            """);
        apply(ctx, MatchFixtures.Id);
        return ctx.Findings;
    }
}
