// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Qlcheck.Languages.CSharp.Catalog;

// validate-before-yield (plan 31, D11): in a `public`, `protected` or `protected internal` iterator (a `yield` outside
// nested lambdas and local functions, async iterators included), each guard statement at the top level of the body
// before the first statement that yields: `if (...) throw new Argument...Exception(...)`, an
// `Argument[Null|OutOfRange]Exception.ThrowIf...` call, or an assignment or local initialized with
// `?? throw new Argument...Exception(...)`. Throws inside loops check elements and are not reported. Finding on the
// guard statement.
internal static class ValidateBeforeYieldPattern
{
    private const string ArgumentPrefix = "Argument";

    private const string ExceptionSuffix = "Exception";

    private const string ThrowIfPrefix = "ThrowIf";

    private static readonly HashSet<string> GuardTypes = new(StringComparer.Ordinal) { "ArgumentException", "ArgumentNullException", "ArgumentOutOfRangeException" };

    public static void Apply(WalkContext ctx, string id)
    {
        foreach (var method in ctx.Nodes(SyntaxKind.MethodDeclaration).OfType<MethodDeclarationSyntax>())
        {
            if (method.Body is not { } body || !IsVisible(method.Modifiers))
            {
                continue;
            }

            var firstYield = body.Statements.IndexOf(Yields);
            if (firstYield < 0)
            {
                continue;
            }

            foreach (var guard in body.Statements.Take(firstYield).Where(IsGuard))
            {
                ctx.Report(id, guard);
            }
        }
    }

    private static bool IsVisible(SyntaxTokenList modifiers) =>
        modifiers.Any(SyntaxKind.PublicKeyword) || (modifiers.Any(SyntaxKind.ProtectedKeyword) && !modifiers.Any(SyntaxKind.PrivateKeyword));

    private static bool Yields(StatementSyntax statement) =>
        statement.DescendantNodesAndSelf(node => node is not (AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax))
            .Any(node => node is YieldStatementSyntax);

    private static bool IsGuard(StatementSyntax statement) =>
        statement switch
        {
            IfStatementSyntax { Else: null } check => ThrowsArgumentException(Single(check.Statement)),
            ExpressionStatementSyntax { Expression: InvocationExpressionSyntax call } => IsThrowIf(call),
            ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax assignment } => IsCoalesceThrow(assignment.Right),
            LocalDeclarationStatementSyntax local => local.Declaration.Variables.Any(variable => variable.Initializer is { Value: var value } && IsCoalesceThrow(value)),
            _ => false,
        };

    private static StatementSyntax Single(StatementSyntax statement) =>
        statement is BlockSyntax { Statements: [var only] } ? only : statement;

    private static bool ThrowsArgumentException(StatementSyntax statement) =>
        statement is ThrowStatementSyntax { Expression: ObjectCreationExpressionSyntax creation } && IsArgumentException(creation.Type);

    private static bool IsThrowIf(InvocationExpressionSyntax call) =>
        call.Expression is MemberAccessExpressionSyntax { Expression: var receiver, Name.Identifier.ValueText: var method }
        && method.StartsWith(ThrowIfPrefix, StringComparison.Ordinal)
        && GuardTypes.Contains(LastName(receiver));

    private static bool IsCoalesceThrow(ExpressionSyntax value) =>
        value is BinaryExpressionSyntax { RawKind: (int)SyntaxKind.CoalesceExpression, Right: ThrowExpressionSyntax { Expression: ObjectCreationExpressionSyntax creation } }
        && IsArgumentException(creation.Type);

    private static bool IsArgumentException(TypeSyntax type)
    {
        var name = LastName(type);
        return name.StartsWith(ArgumentPrefix, StringComparison.Ordinal) && name.EndsWith(ExceptionSuffix, StringComparison.Ordinal);
    }

    private static string LastName(ExpressionSyntax expression) =>
        expression switch
        {
            QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
            MemberAccessExpressionSyntax access => access.Name.Identifier.ValueText,
            SimpleNameSyntax simple => simple.Identifier.ValueText,
            _ => string.Empty,
        };
}
