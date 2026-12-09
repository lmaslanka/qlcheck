using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class RequiredValueInputPatternTests
{
    private const string Id = "required-value-input";

    private const string Header = """
        using System;
        using System.Collections.Generic;
        using System.Text.Json.Serialization;
        using Microsoft.AspNetCore.Builder;
        using Microsoft.AspNetCore.Mvc;
        using Microsoft.AspNetCore.Mvc.ModelBinding;

        """;

    private const string Controller = """
        public class OrdersController : ControllerBase
        {
            [HttpPost] public IActionResult Create([FromBody] Order order) => Ok();
        }

        """;

    [Theory]
    [InlineData("public class Order { public int Quantity { get; set; } }", "Quantity", "It is bound by `OrdersController.Create`.")]
    [InlineData("public class Order { public bool Urgent { get; init; } }", "Urgent", "It is bound by `OrdersController.Create`.")]
    [InlineData("public enum Status { New, Done } public class Order { public Status State { get; set; } }", "State", "It is bound by `OrdersController.Create`.")]
    [InlineData("public class Order { public DateTime At { get; set; } }", "At", "It is bound by `OrdersController.Create`.")]
    [InlineData("public record Order(int Quantity);", "Quantity", "It is bound by `OrdersController.Create`.")]
    [InlineData("public class Order { public Address? Ship { get; set; } } public class Address { public int Zip { get; set; } }", "Zip", "It is bound by `OrdersController.Create`.")]
    [InlineData("public class Order { public List<Line> Lines { get; set; } = []; } public class Line { public int Count { get; set; } }", "Count", "It is bound by `OrdersController.Create`.")]
    public void Apply_reports_a_value_property_of_a_request_model(string model, string property, string detail)
    {
        var source = Header + Controller + model;

        var finding = Assert.Single(Run(source));

        Assert.Equal($"{MatchFixtures.Message} {detail}", finding.Message);
        Assert.Equal(MatchFixtures.ColumnOfLast(source, property), finding.Column);
    }

    [Fact]
    public void Apply_reports_a_minimal_api_body_parameter()
    {
        var source = $$"""
            {{Header}}
            public class Order { public int Quantity { get; set; } }

            public static class Endpoints
            {
                public static void Map(WebApplication app) => app.MapPost("orders", ([FromBody] Order order) => order);
            }
            """;

        var finding = Assert.Single(Run(source));

        Assert.Equal($"{MatchFixtures.Message} It is bound by the `orders` endpoint.", finding.Message);
    }

    [Fact]
    public void Apply_reports_a_model_declared_in_another_file()
    {
        Assert.Single(Run(Header + Controller, $"{Header}public class Order {{ public int Quantity {{ get; set; }} }}"));
    }

    [Theory]
    [InlineData("public class Order { public int? Quantity { get; set; } }")]
    [InlineData("public class Order { public required int Quantity { get; set; } }")]
    [InlineData("public class Order { [JsonRequired] public int Quantity { get; set; } }")]
    [InlineData("public class Order { [BindRequired] public int Quantity { get; set; } }")]
    [InlineData("public class Order { [JsonIgnore] public int Quantity { get; set; } }")]
    [InlineData("public class Order { [BindNever] public int Quantity { get; set; } }")]
    [InlineData("public class Order { public int Quantity { get; } }")]
    [InlineData("public class Order { public string Name { get; set; } = \"\"; }")]
    [InlineData("public class Order { public static int Count { get; set; } }")]
    [InlineData("public record Order([property: JsonRequired] int Quantity);")]
    public void Apply_skips_nullable_required_ignored_read_only_and_reference_properties(string model)
    {
        Assert.Empty(Run(Header + Controller + model));
    }

    [Theory]
    [InlineData("public class OrdersController : ControllerBase { [HttpPost] public IActionResult Create([FromServices] Order order) => Ok(); } public class Order { public int Quantity { get; set; } }")]
    [InlineData("public class Order { public int Quantity { get; set; } } public static class Endpoints { public static void Map(WebApplication app) => app.MapPost(\"orders\", (Order order) => order); }")]
    [InlineData("public class Order { public int Quantity { get; set; } }")]
    public void Apply_skips_services_unattributed_endpoint_parameters_and_unused_types(string declarations)
    {
        Assert.Empty(Run(Header + declarations));
    }

    [Fact]
    public void Apply_skips_a_model_outside_the_reported_files()
    {
        var trees = new[] { Header + Controller, $"{Header}public class Order {{ public int Quantity {{ get; set; }} }}" };

        Assert.Empty(Run(trees, reported: 1));
    }

    private static IReadOnlyList<Finding> Run(params string[] sources) => Run(sources, sources.Length);

    private static IReadOnlyList<Finding> Run(string[] sources, int reported)
    {
        var trees = sources.Append(AspNetCoreStubs.Source)
            .Select((source, i) => CSharpTrees.Parse(new SourceFile($"File{i}.cs", source)))
            .ToList();
        var compilation = CSharpCompilations.Create("fixture", trees);
        var messages = new Dictionary<string, string>(StringComparer.Ordinal) { [Id] = MatchFixtures.Message };
        var ctx = new CompilationContext(compilation, trees.Take(reported).ToHashSet(), messages);
        RequiredValueInputPattern.Apply(ctx, Id);
        return ctx.Findings;
    }
}
