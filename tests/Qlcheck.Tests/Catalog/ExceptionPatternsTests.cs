using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public class ExceptionPatternsTests
{
    [Fact]
    public void ExceptionChecks_ignore_a_call_to_Record_Exception()
    {
        var ctx = MatchFixtures.Context(
            """
            class C
            {
                void M()
                {
                    var exception = Record.Exception(() => Work());
                }

                static void Work() { }
            }
            """);

        ExceptionPatterns.ExceptionNameExtends(ctx, MatchFixtures.Id);
        ExceptionPatterns.ExceptionPublic(ctx, MatchFixtures.Id);
        ExceptionPatterns.ExceptionStandardConstructors(ctx, MatchFixtures.Id);
        ExceptionPatterns.ThrowCreatedException(ctx, MatchFixtures.Id);

        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void ExceptionNameExtends_flags_a_class_named_like_exception_that_does_not_extend_exception()
    {
        var ctx = MatchFixtures.Context("public class FooException { }");
        ExceptionPatterns.ExceptionNameExtends(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void ExceptionNameExtends_ignores_a_class_that_extends_exception()
    {
        var ctx = MatchFixtures.Context("public class FooException : Exception { public FooException() { } }");
        ExceptionPatterns.ExceptionNameExtends(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void ExceptionPublic_flags_an_internal_exception_type()
    {
        var ctx = MatchFixtures.Context("internal sealed class FooException : Exception { }");
        ExceptionPatterns.ExceptionPublic(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void ExceptionPublic_ignores_a_public_exception_type()
    {
        var ctx = MatchFixtures.Context("public sealed class FooException : Exception { }");
        ExceptionPatterns.ExceptionPublic(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Theory]
    [InlineData("internal class Outer { public sealed class FooException : Exception { } }", 1)]
    [InlineData("public class Outer { public sealed class FooException : Exception { } }", 0)]
    [InlineData("public class Outer { private sealed class FooException : Exception { } }", 1)]
    [InlineData("sealed class FooException : Exception { }", 1)]
    public void ExceptionPublic_reports_exception_types_another_assembly_cannot_reach(string source, int count)
    {
        var ctx = MatchFixtures.Context($"using System;\n{source}");
        ExceptionPatterns.ExceptionPublic(ctx, MatchFixtures.Id);
        Assert.Equal(count, ctx.Findings.Count);
    }

    [Fact]
    public void ExceptionStandardConstructors_flags_a_type_missing_the_standard_constructors()
    {
        var ctx = MatchFixtures.Context("public class FooException : Exception { }");
        ExceptionPatterns.ExceptionStandardConstructors(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void ExceptionStandardConstructors_ignores_a_type_with_all_standard_constructors()
    {
        var ctx = MatchFixtures.Context(
            """
            public class FooException : Exception
            {
                public FooException() { }

                public FooException(string message) : base(message) { }

                public FooException(string message, Exception innerException) : base(message, innerException) { }
            }
            """);
        ExceptionPatterns.ExceptionStandardConstructors(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void ThrowCreatedException_flags_a_discarded_exception_object()
    {
        var ctx = MatchFixtures.Context("class C { void M() { new InvalidOperationException(\"x\"); } }");
        ExceptionPatterns.ThrowCreatedException(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void ThrowCreatedException_ignores_an_exception_that_is_thrown()
    {
        var ctx = MatchFixtures.Context("class C { void M() { throw new InvalidOperationException(\"x\"); } }");
        ExceptionPatterns.ThrowCreatedException(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void CatchOnlyRethrow_ignores_a_catch_that_wraps_with_a_new_exception_and_inner_exception()
    {
        var ctx = MatchFixtures.Context(
            """
            class C
            {
                void M(System.Action work)
                {
                    try
                    {
                        work();
                    }
                    catch (System.InvalidOperationException ex)
                    {
                        throw new System.ApplicationException("failed", ex);
                    }
                }
            }
            """);
        ExceptionPatterns.CatchOnlyRethrow(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void CatchOnlyRethrow_ignores_a_filtered_catch_that_translates_to_a_new_exception()
    {
        var ctx = MatchFixtures.Context(
            """
            class C
            {
                void M(System.Action check)
                {
                    try
                    {
                        check();
                    }
                    catch (System.Exception exception) when (exception is System.ArgumentException)
                    {
                        throw new System.ApplicationException("Token rejected.");
                    }
                }
            }
            """);
        ExceptionPatterns.CatchOnlyRethrow(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void CatchOnlyRethrow_flags_a_catch_whose_only_statement_is_a_bare_rethrow()
    {
        var ctx = MatchFixtures.Context(
            """
            class C
            {
                void M(System.Action work)
                {
                    try
                    {
                        work();
                    }
                    catch (System.InvalidOperationException)
                    {
                        throw;
                    }
                }
            }
            """);
        ExceptionPatterns.CatchOnlyRethrow(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void CatchOnlyRethrow_flags_a_catch_that_only_rethrows_the_caught_variable()
    {
        var ctx = MatchFixtures.Context(
            """
            class C
            {
                void M(System.Action work)
                {
                    try
                    {
                        work();
                    }
                    catch (System.InvalidOperationException ex)
                    {
                        throw ex;
                    }
                }
            }
            """);
        ExceptionPatterns.CatchOnlyRethrow(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }
}
