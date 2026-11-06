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
