// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// verify-server-certificate (plan 30, D9): an accept-all callback set (`=` or `+=`) on one of the four certificate
// callback properties or passed as `SslStream`'s `userCertificateValidationCallback`, and any reference to
// `HttpClientHandler.DangerousAcceptAnyServerCertificateValidator`. Accept-all: a lambda or anonymous method, or a
// method group naming a method with source, whose expression body or every `return` is constant `true` and that has no
// `throw`. Test files and generated code are skipped (D1). Finding on the assignment, argument or reference.
internal static class ServerCertificatePattern
{
    private const string SslStreamType = "System.Net.Security.SslStream";

    private const string CallbackParameter = "userCertificateValidationCallback";

    private const string HandlerType = "System.Net.Http.HttpClientHandler";

    private const string AcceptAnyValidator = "DangerousAcceptAnyServerCertificateValidator";

    private static readonly HashSet<string> CallbackProperties = new(StringComparer.Ordinal)
    {
        "System.Net.ServicePointManager.ServerCertificateValidationCallback",
        "System.Net.HttpWebRequest.ServerCertificateValidationCallback",
        "System.Net.Http.HttpClientHandler.ServerCertificateCustomValidationCallback",
        "System.Net.Security.SslClientAuthenticationOptions.RemoteCertificateValidationCallback",
    };

    public static void Apply(WalkContext ctx, string id)
    {
        if (SecurityFiles.IsSkipped(ctx))
        {
            return;
        }

        var assignments = ctx.Nodes(SyntaxKind.SimpleAssignmentExpression).Concat(ctx.Nodes(SyntaxKind.AddAssignmentExpression))
            .OfType<AssignmentExpressionSyntax>()
            .Where(assignment => IsCallbackProperty(ctx.Model, assignment.Left) && AcceptsAll(ctx.Model, assignment.Right));
        var arguments = ctx.Nodes(SyntaxKind.Argument).OfType<ArgumentSyntax>()
            .Where(argument => IsSslStreamCallback(ctx.Model, argument) && AcceptsAll(ctx.Model, argument.Expression));
        var validators = ctx.Nodes(SyntaxKind.SimpleMemberAccessExpression)
            .Where(access => ctx.Model.GetSymbolInfo(access).Symbol is IPropertySymbol { Name: AcceptAnyValidator, ContainingType: var type } && Symbols.QualifiedName(type) == HandlerType);
        foreach (var node in assignments.Concat<SyntaxNode>(arguments).Concat(validators).OrderBy(node => node.SpanStart))
        {
            ctx.Report(id, node);
        }
    }

    private static bool IsCallbackProperty(SemanticModel model, ExpressionSyntax target) =>
        model.GetSymbolInfo(target).Symbol is IPropertySymbol { ContainingType: var owner } property
        && CallbackProperties.Contains($"{Symbols.QualifiedName(owner)}.{property.Name}");

    private static bool IsSslStreamCallback(SemanticModel model, ArgumentSyntax argument) =>
        model.GetOperation(argument) is IArgumentOperation { Parameter: { Name: CallbackParameter, ContainingSymbol: IMethodSymbol { MethodKind: MethodKind.Constructor, ContainingType: var type } } }
        && Symbols.QualifiedName(type) == SslStreamType;

    private static bool AcceptsAll(SemanticModel model, ExpressionSyntax callback) =>
        callback switch
        {
            AnonymousFunctionExpressionSyntax function => AlwaysTrue(function.ExpressionBody, function.Block, model),
            IdentifierNameSyntax or MemberAccessExpressionSyntax => model.GetSymbolInfo(callback).Symbol is IMethodSymbol method && MethodAlwaysTrue(method, model),
            _ => false,
        };

    // A method with source: in this file its returns are read as constants, in another file as `true` literals.
    private static bool MethodAlwaysTrue(IMethodSymbol method, SemanticModel model) =>
        method.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() is MethodDeclarationSyntax declaration
        && AlwaysTrue(declaration.ExpressionBody?.Expression, declaration.Body, model);

    // Every return value is the constant `true` and nothing throws.
    private static bool AlwaysTrue(ExpressionSyntax? expressionBody, BlockSyntax? block, SemanticModel model)
    {
        if (expressionBody is not null)
        {
            return IsTrue(expressionBody, model);
        }

        if (block is null)
        {
            return false;
        }

        var nodes = block.DescendantNodes(node => node is not (AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax)).ToList();
        var returns = nodes.OfType<ReturnStatementSyntax>().ToList();
        return returns.Count > 0
            && returns.TrueForAll(statement => statement.Expression is { } value && IsTrue(value, model))
            && !nodes.Exists(node => node is ThrowStatementSyntax or ThrowExpressionSyntax);
    }

    private static bool IsTrue(ExpressionSyntax value, SemanticModel model) =>
        model.SyntaxTree == value.SyntaxTree
            ? model.GetConstantValue(value).Value is true
            : value.IsKind(SyntaxKind.TrueLiteralExpression);
}
