using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public class LogPatternsTests
{
    private const string LoggerInterface =
        "interface ILogger { void Information(string template, params object[] args); void Log(string message); void LogError(string message); }";

    [Fact]
    public void ConstantLogTemplate_reports_a_dynamically_built_template()
    {
        var ctx = MatchFixtures.Context(
            LoggerInterface + "\nclass C { void M(ILogger logger, string name) { logger.Information(\"Hello \" + name); } }");
        LogPatterns.ConstantLogTemplate(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void ConstantLogTemplate_ignores_a_literal_template()
    {
        var ctx = MatchFixtures.Context(
            LoggerInterface + "\nclass C { void M(ILogger logger, string name) { logger.Information(\"Hello {Name}\", name); } }");
        LogPatterns.ConstantLogTemplate(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void ConstantLogTemplate_ignores_an_unrelated_information_method()
    {
        var ctx = MatchFixtures.Context(
            "class Widget { public void Information(string s) { } } class C { void M(Widget w, string name) { w.Information(\"Hello \" + name); } }");
        LogPatterns.ConstantLogTemplate(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void LogArgumentPosition_reports_a_mismatched_argument_count()
    {
        var ctx = MatchFixtures.Context(
            LoggerInterface + "\nclass C { void M(ILogger logger, string name) { logger.Information(\"Hello {Name}\", name, name); } }");
        LogPatterns.LogArgumentPosition(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void LogArgumentPosition_ignores_a_matching_argument_count()
    {
        var ctx = MatchFixtures.Context(
            LoggerInterface + "\nclass C { void M(ILogger logger, string name) { logger.Information(\"Hello {Name}\", name); } }");
        LogPatterns.LogArgumentPosition(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    private const string ExceptionFirstLoggerInterface =
        "interface ILogger { void Information(System.Exception ex, string template, params object[] args); void Information(string template, params object[] args); void Log(string message); void LogError(string message); }";

    [Fact]
    public void LogArgumentPosition_ignores_a_matching_argument_count_on_an_exception_first_overload()
    {
        var ctx = MatchFixtures.Context(
            ExceptionFirstLoggerInterface
            + "\nclass C { void M(ILogger logger, System.Exception ex, string id) { logger.Information(ex, \"Processing {Id}\", id); } }");
        LogPatterns.LogArgumentPosition(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void ConstantLogTemplate_ignores_a_literal_template_on_an_exception_first_overload()
    {
        var ctx = MatchFixtures.Context(
            ExceptionFirstLoggerInterface
            + "\nclass C { void M(ILogger logger, System.Exception ex, string id) { logger.Information(ex, \"Processing {Id}\", id); } }");
        LogPatterns.ConstantLogTemplate(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void LogPlaceholderOrder_reports_descending_numeric_placeholders()
    {
        var ctx = MatchFixtures.Context(
            LoggerInterface + "\nclass C { void M(ILogger logger, string a, string b) { logger.Information(\"{1} {0}\", a, b); } }");
        LogPatterns.LogPlaceholderOrder(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void LogPlaceholderOrder_ignores_ascending_numeric_placeholders()
    {
        var ctx = MatchFixtures.Context(
            LoggerInterface + "\nclass C { void M(ILogger logger, string a, string b) { logger.Information(\"{0} {1}\", a, b); } }");
        LogPatterns.LogPlaceholderOrder(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void LogPlaceholderPascalCase_reports_a_camel_case_placeholder()
    {
        var ctx = MatchFixtures.Context(
            LoggerInterface + "\nclass C { void M(ILogger logger, string name) { logger.Information(\"Hello {userName}\", name); } }");
        LogPatterns.LogPlaceholderPascalCase(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void LogPlaceholderPascalCase_ignores_a_pascal_case_placeholder()
    {
        var ctx = MatchFixtures.Context(
            LoggerInterface + "\nclass C { void M(ILogger logger, string name) { logger.Information(\"Hello {UserName}\", name); } }");
        LogPatterns.LogPlaceholderPascalCase(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void LogTemplateSyntax_reports_an_unbalanced_brace()
    {
        var ctx = MatchFixtures.Context(
            LoggerInterface + "\nclass C { void M(ILogger logger, string name) { logger.Information(\"Hello {Name\", name); } }");
        LogPatterns.LogTemplateSyntax(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void LogTemplateSyntax_ignores_balanced_braces()
    {
        var ctx = MatchFixtures.Context(
            LoggerInterface + "\nclass C { void M(ILogger logger, string name) { logger.Information(\"Hello {Name}\", name); } }");
        LogPatterns.LogTemplateSyntax(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void UniqueLogPlaceholder_reports_a_duplicate_name()
    {
        var ctx = MatchFixtures.Context(
            LoggerInterface + "\nclass C { void M(ILogger logger, string a, string b) { logger.Information(\"{Name} {Name}\", a, b); } }");
        LogPatterns.UniqueLogPlaceholder(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void UniqueLogPlaceholder_ignores_distinct_names()
    {
        var ctx = MatchFixtures.Context(
            LoggerInterface + "\nclass C { void M(ILogger logger, string a, string b) { logger.Information(\"{FirstName} {LastName}\", a, b); } }");
        LogPatterns.UniqueLogPlaceholder(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void LogCaughtException_reports_a_log_call_missing_the_exception()
    {
        var ctx = MatchFixtures.Context(
            LoggerInterface + "\nclass C { void M(ILogger logger) { try { } catch (System.Exception ex) { logger.Log(\"failed\"); } } }");
        LogPatterns.LogCaughtException(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void LogCaughtException_ignores_a_log_call_referencing_the_exception()
    {
        var ctx = MatchFixtures.Context(
            LoggerInterface + "\nclass C { void M(ILogger logger) { try { } catch (System.Exception ex) { logger.Log(ex.Message); } } }");
        LogPatterns.LogCaughtException(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void LogOrRethrow_reports_logging_and_rethrowing_together()
    {
        var ctx = MatchFixtures.Context(
            LoggerInterface + "\nclass C { void M(ILogger logger) { try { } catch (System.Exception ex) { logger.Log(ex.Message); throw; } } }");
        LogPatterns.LogOrRethrow(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void LogOrRethrow_ignores_logging_without_rethrowing()
    {
        var ctx = MatchFixtures.Context(
            LoggerInterface + "\nclass C { void M(ILogger logger) { try { } catch (System.Exception ex) { logger.Log(ex.Message); } } }");
        LogPatterns.LogOrRethrow(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void AzureFunctionLogsFailure_reports_an_azure_function_catch_that_does_not_log()
    {
        var ctx = MatchFixtures.Context(
            LoggerInterface
            + "\nclass C { [FunctionName(\"Run\")] void M(ILogger logger) { try { } catch (System.Exception) { throw; } } }");
        LogPatterns.AzureFunctionLogsFailure(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void AzureFunctionLogsFailure_ignores_an_azure_function_catch_that_logs()
    {
        var ctx = MatchFixtures.Context(
            LoggerInterface
            + "\nclass C { [FunctionName(\"Run\")] void M(ILogger logger) { try { } catch (System.Exception ex) { logger.LogError(ex.Message); } } }");
        LogPatterns.AzureFunctionLogsFailure(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void AzureFunctionLogsFailure_ignores_a_catch_outside_an_azure_function()
    {
        var ctx = MatchFixtures.Context(
            LoggerInterface
            + "\nclass C { void M(ILogger logger) { try { } catch (System.Exception) { throw; } } }");
        LogPatterns.AzureFunctionLogsFailure(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }
}
