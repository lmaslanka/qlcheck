// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

internal static class MetricMatch
{
    private const string OpenDetail = "(";

    private const string CloseDetail = ")";

    private static readonly Dictionary<string, Action<WalkContext, string>> ByName =
        new(StringComparer.Ordinal)
        {
            [MetricNames.Cyclomatic] = Cyclomatic,
            [MetricNames.Cognitive] = Cognitive,
            [MetricNames.Nesting] = Nesting,
            [MetricNames.Parameters] = Parameters,
            [MetricNames.FileLength] = FileLength,
            [MetricNames.FunctionLength] = FunctionLength,
            [MetricNames.Inheritance] = Inheritance,
            [MetricNames.Coupling] = Coupling,
            [MetricNames.Arity] = Arity,
            [MetricNames.CaseLength] = CaseLength,
            [MetricNames.Expression] = Expression,
            [MetricNames.SwitchCases] = SwitchCases,
            [MetricNames.Logs] = Logs,
        };

    public static void Report(WalkContext ctx, string id, string metric)
    {
        if (ByName.TryGetValue(metric, out var apply))
        {
            apply(ctx, id);
        }
    }

    private static void Cyclomatic(WalkContext ctx, string id) =>
        ReportOver(ctx, id, MetricScores.Methods(ctx), MetricScores.Cyclomatic, Thresholds.MethodComplexity);

    private static void Cognitive(WalkContext ctx, string id)
    {
        foreach (var node in MetricScores.Methods(ctx))
        {
            var limit = node.IsKind(SyntaxKind.PropertyDeclaration)
                ? Thresholds.CognitiveProperty
                : Thresholds.CognitiveMethod;
            var score = MetricScores.Cognitive(node);
            if (score > limit)
            {
                ctx.Report(id, node, Detail(score));
            }
        }
    }

    private static void Nesting(WalkContext ctx, string id) =>
        ReportOver(ctx, id, MetricScores.Methods(ctx), MetricScores.Nesting, Thresholds.NestingDepth);

    private static void Parameters(WalkContext ctx, string id) =>
        ReportOver(ctx, id, ctx.Nodes(SyntaxKind.MethodDeclaration), Shapes.ParameterCount, Thresholds.TooManyParameters);

    private static void FileLength(WalkContext ctx, string id)
    {
        var score = Shapes.FileLines(ctx.Text);
        if (score > Thresholds.FileLength)
        {
            ctx.Report(id, ctx.Tree.GetRoot(), Detail(score));
        }
    }

    private static void FunctionLength(WalkContext ctx, string id) =>
        ReportOver(ctx, id, ctx.Nodes(SyntaxKind.MethodDeclaration), Shapes.LineSpan, Thresholds.FunctionLength);

    private static void Inheritance(WalkContext ctx, string id) =>
        ReportOver(ctx, id, MetricScores.Types(ctx), node => Symbols.InheritanceDepth(ctx, node), Thresholds.InheritanceDepth);

    private static void Coupling(WalkContext ctx, string id) =>
        ReportOver(ctx, id, MetricScores.Types(ctx), MetricScores.Coupling, Thresholds.ClassCoupling);

    private static void Arity(WalkContext ctx, string id)
    {
        ReportOver(ctx, id, MetricScores.Types(ctx), TypeArity, Thresholds.TypeArity);
        ReportOver(ctx, id, ctx.Nodes(SyntaxKind.MethodDeclaration), MethodArity, Thresholds.MethodArity);
    }

    private static void CaseLength(WalkContext ctx, string id) =>
        ReportOver(ctx, id, ctx.Nodes(SyntaxKind.SwitchSection), Shapes.LineSpan, Thresholds.CaseLength);

    private static void Expression(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.IfStatement))
        {
            ReportExpression(ctx, id, node);
        }
    }

    private static void SwitchCases(WalkContext ctx, string id) =>
        ReportOver(ctx, id, ctx.Nodes(SyntaxKind.SwitchStatement), SectionCount, Thresholds.SwitchCases);

    private static void Logs(WalkContext ctx, string id) =>
        ReportOver(ctx, id, ctx.Nodes(SyntaxKind.MethodDeclaration), MetricScores.LogCalls, Thresholds.TooManyLogs);

    private static int TypeArity(SyntaxNode node) =>
        node is TypeDeclarationSyntax { TypeParameterList: { } list } ? list.Parameters.Count : 0;

    private static int MethodArity(SyntaxNode node) =>
        node is MethodDeclarationSyntax { TypeParameterList: { } list } ? list.Parameters.Count : 0;

    private static int SectionCount(SyntaxNode node) =>
        node is SwitchStatementSyntax statement ? statement.Sections.Count : 0;

    // Reports every node whose score is over the threshold, with the score as the detail.
    private static void ReportOver(
        WalkContext ctx, string id, IEnumerable<SyntaxNode> nodes, Func<SyntaxNode, int> score, int threshold)
    {
        foreach (var node in nodes)
        {
            var value = score(node);
            if (value > threshold)
            {
                ctx.Report(id, node, Detail(value));
            }
        }
    }

    private static void ReportExpression(WalkContext ctx, string id, SyntaxNode node)
    {
        if (node is not IfStatementSyntax statement)
        {
            return;
        }

        var score = MetricScores.BoolOps(statement.Condition);
        if (score > Thresholds.ExpressionComplexity)
        {
            ctx.Report(id, statement.Condition, Detail(score));
        }
    }

    private static string Detail(int score) => $"{OpenDetail}{score}{CloseDetail}";
}
