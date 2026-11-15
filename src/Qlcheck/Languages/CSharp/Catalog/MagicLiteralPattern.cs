// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// A literal repeated in a file. Inside a test method a literal counts only with the same literal in that test: each
// test is its own specification, so a value repeated across tests is not one value to name (plan 14). The expected
// value passed to Assert.* is never counted.
internal static class MagicLiteralPattern
{
    private const string AssertName = "Assert";

    // Where a group of repeats was counted.
    internal enum Scope
    {
        File,
        Test,
    }

    public static void Apply(WalkContext ctx, string id)
    {
        var groups = ctx.Tree.GetRoot()
            .DescendantNodes()
            .OfType<LiteralExpressionSyntax>()
            .Where(LiteralContext.IsCandidate)
            .Where(literal => !IsAssertExpected(literal))
            .GroupBy(literal => (literal.Kind(), literal.Token.Value, TestMethodOf(literal)));

        foreach (var group in groups)
        {
            var literals = group.ToList();
            if (literals.Count < Thresholds.MagicLiteralRepeats)
            {
                continue;
            }

            var scope = group.Key.Item3 is null ? Scope.File : Scope.Test;
            foreach (var literal in literals)
            {
                ctx.ReportCustom(id, literal, Message(literal, literals.Count, scope));
            }
        }
    }

    public static string NumberMessage(string literal, int count, Scope scope) =>
        $"Magic number {literal} is used {count} times in {Where(scope)}; make it a named const or enum member.";

    public static string StringMessage(string literal, int count, Scope scope) =>
        $"Magic string \"{literal}\" is used {count} times in {Where(scope)}; make it a named const.";

    private static string Where(Scope scope) => scope == Scope.Test ? "this test" : "this file";

    private static string Message(LiteralExpressionSyntax literal, int count, Scope scope) =>
        literal.IsKind(SyntaxKind.StringLiteralExpression)
            ? StringMessage(LiteralContext.Truncate(literal.Token.ValueText), count, scope)
            : NumberMessage(literal.Token.Text, count, scope);

    // The enclosing method when it carries a test attribute (syntax only: the row runs without a semantic model).
    // Local functions and lambdas count with the method they are in.
    private static MethodDeclarationSyntax? TestMethodOf(LiteralExpressionSyntax literal) =>
        literal.FirstAncestorOrSelf<MethodDeclarationSyntax>() is { } method && IsTestMethod(method) ? method : null;

    private static bool IsTestMethod(MethodDeclarationSyntax method) =>
        method.AttributeLists
            .SelectMany(list => list.Attributes)
            .Any(attribute => TestMethods.AttributeNames.Contains(Names.Attribute(attribute)));

    // The first argument of `Assert.X(...)`: the expected value, which is what the test specifies.
    private static bool IsAssertExpected(LiteralExpressionSyntax literal) =>
        LiteralContext.ValueExpression(literal).Parent is ArgumentSyntax
        {
            Parent: ArgumentListSyntax { Parent: InvocationExpressionSyntax invocation } arguments,
        } argument
        && arguments.Arguments.IndexOf(argument) == 0
        && invocation.Expression is MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax { Identifier.ValueText: AssertName } };
}
