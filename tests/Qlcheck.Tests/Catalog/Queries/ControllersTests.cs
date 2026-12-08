using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Tests;

public sealed class ControllersTests
{
    [Theory]
    [InlineData("public class OrdersController : ControllerBase { }", "OrdersController", true)]
    [InlineData("public class OrdersController : Controller { }", "OrdersController", true)]
    [InlineData("public class Orders { }", "Orders", false)]
    [InlineData("public class OrdersController { }", "OrdersController", false)]
    public void IsController_is_true_for_a_ControllerBase_subclass(string declaration, string name, bool expected)
    {
        Assert.Equal(expected, Controllers.IsController(Type(declaration, name)));
    }

    [Theory]
    [InlineData("[ApiController] public class OrdersController : ControllerBase { }", true)]
    [InlineData("[ApiController] public abstract class ApiBase : ControllerBase { } public class OrdersController : ApiBase { }", true)]
    [InlineData("public class OrdersController : ControllerBase { }", false)]
    public void IsApiController_reads_the_type_and_its_bases(string declaration, bool expected)
    {
        Assert.Equal(expected, Controllers.IsApiController(Type(declaration, "OrdersController")));
    }

    [Fact]
    public void IsApiController_reads_the_assembly()
    {
        Assert.True(Controllers.IsApiController(Type("public class OrdersController : ControllerBase { }", "OrdersController", "[assembly: ApiController]")));
    }

    [Theory]
    [InlineData("public IActionResult List() => Ok();", true)]
    [InlineData("public async System.Threading.Tasks.Task<IActionResult> List() { await System.Threading.Tasks.Task.Yield(); return Ok(); }", true)]
    [InlineData("[NonAction] public IActionResult List() => Ok();", false)]
    [InlineData("public static IActionResult List() => new OkResult();", false)]
    [InlineData("private IActionResult List() => Ok();", false)]
    [InlineData("public override string ToString() => \"\";", false)]
    public void IsAction_is_an_ordinary_public_instance_method_of_a_controller(string member, bool expected)
    {
        var type = Type($"public class OrdersController : ControllerBase {{ {member} }}", "OrdersController");

        var method = type.GetMembers().OfType<IMethodSymbol>().Single(method => method.MethodKind == MethodKind.Ordinary || method.IsOverride);

        Assert.Equal(expected, Controllers.IsAction(method));
    }

    [Fact]
    public void IsAction_is_false_outside_a_controller()
    {
        var type = Type("public class Orders { public int List() => 1; }", "Orders");

        Assert.False(Controllers.IsAction(type.GetMembers("List").OfType<IMethodSymbol>().Single()));
    }

    private static INamedTypeSymbol Type(string declaration, string name, string assemblyAttributes = "")
    {
        var ctx = MatchFixtures.Context($$"""
            using Microsoft.AspNetCore.Mvc;
            {{assemblyAttributes}}

            {{declaration}}

            {{AspNetCoreStubs.Source}}
            """);
        var node = ctx.Tree.GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>().First(type => type.Identifier.ValueText == name);
        return (INamedTypeSymbol)ctx.Model.GetDeclaredSymbol(node)!;
    }
}
