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

    private static IReadOnlyList<Finding> Run(Action<WalkContext, string> apply, string types)
    {
        var ctx = MatchFixtures.Context($$"""
            using System.Collections.Generic;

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
