// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// Rows about test classes and test methods (plan 13 split them out of Patterns).
internal static class TestPatterns
{
    private const string TaskTypeName = "Task";

    private const string FactName = "Fact";

    private const string TestName = "Test";

    private const string TestsSuffix = "Tests";

    private const string TestSuffix = "Test";

    private const string TestMethodName = "TestMethod";

    private const string DataTestMethodName = "DataTestMethod";

    private const string TestCaseName = "TestCase";

    private const string TestCaseSourceName = "TestCaseSource";

    private const string IgnoreName = "Ignore";

    private const string SkipName = "Skip";

    private const string SleepName = "Sleep";

    private const string VoidName = "void";

    private const string TheoryName = "Theory";

    public static void TestIgnored(WalkContext ctx, string id) =>
        KindMatch.Where(ctx, id, SyntaxKind.Attribute, IsIgnore);

    public static void TestCase(WalkContext ctx, string id) =>
        KindMatch.Where(ctx, id, SyntaxKind.ClassDeclaration, MissingTest);

    public static void TestSignature(WalkContext ctx, string id) =>
        KindMatch.Where(ctx, id, SyntaxKind.MethodDeclaration, BadTestSignature);

    public static void TestSleep(WalkContext ctx, string id) =>
        InvokeMatch.Report(ctx, id, SleepName, null);

    // Marked [Fact], [Test] or [Theory]: the attributes whose methods are named for what they test, not "...Async".
    internal static bool HasTestAttribute(SyntaxNode node) =>
        Shapes.HasAttribute(node, FactName) || Shapes.HasAttribute(node, TestName) || Shapes.HasAttribute(node, TheoryName);

    private static bool IsIgnore(SyntaxNode node)
    {
        var name = Names.Attribute(node);
        if (name == IgnoreName)
        {
            return true;
        }

        return name == FactName && node.ToString().Contains(SkipName, StringComparison.Ordinal);
    }

    private static bool MissingTest(SyntaxNode node)
    {
        if (!TypeFacts.EndsWith(node, TestsSuffix) && !TypeFacts.EndsWith(node, TestSuffix))
        {
            return false;
        }

        foreach (var child in node.DescendantNodes())
        {
            if (IsTestCaseAttribute(Names.Attribute(child)))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsTestCaseAttribute(string name) =>
        name is FactName or TheoryName or TestName or TestCaseName or TestCaseSourceName
            or TestMethodName or DataTestMethodName
        || name.EndsWith(FactName, StringComparison.Ordinal)
        || name.EndsWith(TheoryName, StringComparison.Ordinal);

    private static bool BadTestSignature(SyntaxNode node)
    {
        if (!Shapes.HasAttribute(node, FactName) && !Shapes.HasAttribute(node, TestName))
        {
            return false;
        }

        if (node is not MethodDeclarationSyntax method)
        {
            return false;
        }

        if (Shapes.ParameterCount(method) > 0)
        {
            return true;
        }

        var returnText = Names.TypeText(method.ReturnType);
        var isAsync = Shapes.HasModifier(method, SyntaxKind.AsyncKeyword);

        if (isAsync)
        {
            return returnText == VoidName;
        }

        return returnText != VoidName && returnText != TaskTypeName;
    }
}
