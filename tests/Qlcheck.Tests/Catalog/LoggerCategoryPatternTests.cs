using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class LoggerCategoryPatternTests
{
    [Theory]
    [InlineData("class OrderService(ILogger<UserService> log) { }", "OrderService")]
    [InlineData("class OrderService { public OrderService(ILogger<UserService> log) { } }", "OrderService")]
    [InlineData("struct OrderService { public OrderService(ILogger<UserService> log) { } }", "OrderService")]
    [InlineData("record OrderService(ILogger<UserService> Log);", "OrderService")]
    [InlineData("class Repository<T>(ILogger<UserService> log) { }", "Repository<T>")]
    [InlineData("class OrderService(ILogger<UserService>? log) { }", "OrderService")]
    public void Apply_reports_an_injected_logger_of_another_category_on_its_type_argument(string declaration, string replacement)
    {
        var (source, findings) = Run(declaration);

        var finding = Assert.Single(findings);
        Assert.Equal(MatchFixtures.ColumnOfLast(source, "UserService>"), finding.Column);
        Assert.Equal(replacement, finding.Replacement);
        Assert.Equal($"{MatchFixtures.Message} Category `UserService`, used in `{replacement}`.", finding.Message);
    }

    [Theory]
    [InlineData("class Base { } class Derived(ILogger<Base> log) : Base { }", "Base>")]
    [InlineData("interface IOrderService { } class OrderService(ILogger<IOrderService> log) : IOrderService { }", "IOrderService>")]
    [InlineData("class Outer { class Inner(ILogger<Outer> log) { } }", "Outer>")]
    public void Apply_reports_a_base_an_interface_and_an_outer_type(string declaration, string reported)
    {
        var (source, findings) = Run(declaration);

        Assert.Equal(MatchFixtures.ColumnOfLast(source, reported), Assert.Single(findings).Column);
    }

    [Theory]
    [InlineData("class OrderService(ILogger<OrderService> log) { }")]
    [InlineData("class Repository<T>(ILogger<Repository<T>> log) { }")]
    [InlineData("class Decorator<TInner>(ILogger<TInner> log) { }")]
    [InlineData("class OrderService(ILogger log) { }")]
    [InlineData("class OrderService { public void Run(ILogger<UserService> log) { } }")]
    [InlineData("class OrderService { static OrderService() { } public OrderService(ILogger<OrderService> log) { } }")]
    public void Apply_skips_matching_generic_plain_and_method_loggers(string declaration)
    {
        Assert.Empty(Run(declaration).Findings);
    }

    [Theory]
    [InlineData("class OrderService { static readonly ILoggerFactory F = null!; readonly ILogger<UserService> _log = F.CreateLogger<UserService>(); }")]
    [InlineData("class OrderService { readonly ILogger _log; public OrderService(ILoggerFactory f) => _log = f.CreateLogger(typeof(UserService)); }")]
    [InlineData("class OrderService { ILogger? Log { get; set; } void Init(ILoggerFactory f) => Log ??= f.CreateLogger<UserService>(); }")]
    [InlineData("class OrderService { static readonly log4net.ILog Log = log4net.LogManager.GetLogger(typeof(UserService)); }")]
    public void Apply_reports_a_logger_created_for_another_class_and_stored_in_a_member(string declaration)
    {
        var (source, findings) = Run(declaration);

        var finding = Assert.Single(findings);
        Assert.Equal(MatchFixtures.ColumnOfLast(source, "UserService"), finding.Column);
        Assert.Equal("OrderService", finding.Replacement);
    }

    [Theory]
    [InlineData("class OrderService { readonly ILogger _log; public OrderService(ILoggerFactory f) => _log = f.CreateLogger<OrderService>(); }")]
    [InlineData("class OrderService { readonly ILogger _log; public OrderService(ILoggerFactory f) => _log = f.CreateLogger(\"Orders\"); }")]
    [InlineData("class OrderService { readonly ILogger _log; public OrderService(ILoggerFactory f) => _log = f.CreateLogger(nameof(UserService)); }")]
    [InlineData("class OrderService(ILogger<OrderService> log) { } class Startup { object Build(ILoggerFactory f) => new OrderService(f.CreateLogger<OrderService>()); }")]
    [InlineData("class OrderService { void Run(ILoggerFactory f) { var log = f.CreateLogger<UserService>(); } }")]
    [InlineData("class MyLogger { } class OrderService { static readonly NLog.Logger Log = NLog.LogManager.GetLogger(\"x\", typeof(MyLogger)); }")]
    [InlineData("class Startup { readonly ILogger _log; public Startup(ILoggerFactory f) => _log = f.CreateLogger<Startup>(); public OrderService Build(ILoggerFactory f) => new(f.CreateLogger<OrderService>()); } class OrderService(ILogger<OrderService> log) { }")]
    public void Apply_skips_matching_string_and_passed_on_loggers(string declaration)
    {
        Assert.Empty(Run(declaration).Findings);
    }

    [Fact]
    public void Apply_skips_test_files()
    {
        Assert.Empty(Run("class OrderService(ILogger<UserService> log) { }", path: "tests/OrderServiceTests.cs").Findings);
    }

    private static (string Source, IReadOnlyList<Finding> Findings) Run(string declaration, string path = "Repo.cs")
    {
        var source = $$"""
            #nullable enable
            using System;
            using Microsoft.Extensions.Logging;

            class UserService
            {
            }

            {{declaration}}

            {{LoggingStubs.Source}}
            """;
        var ctx = MatchFixtures.Context(source, path: path);
        LoggerCategoryPattern.Apply(ctx, MatchFixtures.Id);
        return (source, ctx.Findings);
    }
}
