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

    // `required` needs C# 11 and .NET 7, `[JsonRequired]` .NET 7 (plan 36, D7): the advice names only what compiles.
    [Theory]
    [InlineData("net8.0", null, true, true)]
    [InlineData("net7.0", "10", false, true)]
    [InlineData("net6.0", null, false, false)]
    [InlineData("netstandard2.0;net8.0", "latest", false, false)]
    [InlineData("net48", "latest", false, false)]
    public void Apply_names_required_and_json_required_only_where_every_target_has_them(string tfms, string? langVersion, bool required, bool jsonRequired)
    {
        var json = CheckCatalog.Messages[Id];
        var advice = (required, jsonRequired) switch
        {
            (true, true) => "Make it nullable and `[Required]`, mark it `required`, or add `[JsonRequired]` (JSON body) or `[BindRequired]` (query, form, route).",
            (false, true) => "Make it nullable and `[Required]`, or add `[JsonRequired]` (JSON body) or `[BindRequired]` (query, form, route).",
            _ => "Make it nullable and `[Required]`, or add `[BindRequired]` (query, form, route).",
        };
        const string premise = "When a request leaves this value out, it silently becomes its default (`0`, `false`, the first enum member), and `[Required]` cannot tell.";

        var finding = Assert.Single(Run([Header + Controller + "public class Order { public int Quantity { get; set; } }"], 1, MatchFixtures.Project(tfms, langVersion), json));

        Assert.Equal($"{premise} {advice} It is bound by `OrdersController.Create`.", finding.Message);
        Assert.StartsWith(premise, json, StringComparison.Ordinal);
    }

    private static IReadOnlyList<Finding> Run(params string[] sources) => Run(sources, sources.Length);

    private static IReadOnlyList<Finding> Run(string[] sources, int reported, ProjectFacts? project = null, string message = MatchFixtures.Message)
    {
        var trees = sources.Append(AspNetCoreStubs.Source)
            .Select((source, i) => CSharpTrees.Parse(new SourceFile($"File{i}.cs", source)))
            .ToList();
        var compilation = CSharpCompilations.Create("fixture", trees);
        var messages = new Dictionary<string, string>(StringComparer.Ordinal) { [Id] = message };
        var ctx = new CompilationContext(compilation, trees.Take(reported).ToHashSet(), messages, project: project);
        RequiredValueInputPattern.Apply(ctx, Id);
        return ctx.Findings;
    }
}
