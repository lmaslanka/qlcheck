using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class NestedGenericSignatureTests
{
    private const string Nested = "System.Collections.Generic.List<System.Collections.Generic.List<int>>";

    [Theory]
    [InlineData($"public class C {{ public {Nested} M() => null; }}")]
    [InlineData($"public class C {{ protected void M({Nested} items) {{ }} }}")]
    [InlineData($"public interface I {{ {Nested} M(); }}")]
    public void A_visible_method_with_a_nested_generic_is_reported(string source)
    {
        Assert.Single(Findings(source));
    }

    [Theory]
    [InlineData($"public class C {{ private {Nested} M() => null; }}")]
    [InlineData($"class C {{ public {Nested} M() => null; }}")]
    [InlineData($"public class C {{ private class Inner {{ public {Nested} M() => null; }} }}")]
    [InlineData("public class C { public System.Collections.Generic.List<int> M() => null; }")]
    public void A_hidden_method_or_a_flat_signature_is_not_reported(string source)
    {
        Assert.Empty(Findings(source));
    }

    private static List<Finding> Findings(string source)
    {
        var ctx = MatchFixtures.Context(source);
        Patterns.NestedGenericSignature(ctx, MatchFixtures.Id);
        return ctx.Findings;
    }
}
