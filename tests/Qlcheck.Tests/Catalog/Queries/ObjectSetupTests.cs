using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Tests;

public sealed class ObjectSetupTests
{
    private const string Method = "Setup";

    [Theory]
    [InlineData("var o = new Options { A = 1, B = 2 };", "A B")]
    [InlineData("var o = new Options { A = 1 }; o.B = 2;", "A B")]
    [InlineData("Options o = null!; o.B = 2; o = new Options { A = 1 };", "A B")]
    [InlineData("Options o = new() { A = 1 }; Use(o); o.C = 3;", "A C")]
    [InlineData("var o = new Options(); var p = o; p.B = 2;", "")]
    [InlineData("var o = new Options(); var other = new Options(); other.B = 2;", "")]
    public void Members_of_a_creation_read_its_initializer_and_its_local(string statements, string expected)
    {
        var ctx = Context($"void {Method}() {{ {statements} }}");
        var creation = ctx.Tree.GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>().First(method => method.Identifier.ValueText == Method).DescendantNodes().OfType<BaseObjectCreationExpressionSyntax>().First();

        var members = ObjectSetup.Members(ctx.Model, creation).Select(member => member.Name);

        Assert.Equal(expected, string.Join(' ', members));
    }

    [Fact]
    public void Members_of_a_receiver_read_assignments_through_it_in_the_function()
    {
        var ctx = Context("void M(Host h) { Configure(o => { o.Settings.A = 1; o.Settings.C = 3; o.Other.B = 2; }); }");
        var lambda = ctx.Tree.GetRoot().DescendantNodes().OfType<LambdaExpressionSyntax>().First();
        var receiver = lambda.DescendantNodes().OfType<MemberAccessExpressionSyntax>().First(access => access.ToString() == "o.Settings");

        var members = ObjectSetup.Members(ctx.Model, receiver, lambda).Select(member => member.Name);

        Assert.Equal("A C", string.Join(' ', members));
    }

    private static WalkContext Context(string member) =>
        MatchFixtures.Context($$"""
            using System;

            class Options { public int A { get; set; } public int B { get; set; } public int C { get; set; } }
            class Host { public Options Settings { get; } = new(); public Options Other { get; } = new(); }

            class K
            {
                {{member}}

                static void Use(Options o) { }
                static void Configure(Action<Host> configure) { }
            }
            """);
}
