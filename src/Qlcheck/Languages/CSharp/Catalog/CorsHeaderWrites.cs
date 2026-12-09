// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// restrict-cors written by hand (plan 37, D4 to D6): an `Access-Control-Allow-Origin` header set on an
// `IHeaderDictionary` (`HeaderWrites`) to the constant "*", or to the request's `Origin` header echoed unchecked:
// directly or through a local initialized from it and not written before the header (through conversions and
// `.ToString()`). The echo is checked when a condition of the function holds an origin check: the local, or any `Origin`
// read, other than as a null or empty test; or a call to a method outside the `System` and `Microsoft` namespaces handed
// an `HttpContext`, `HttpRequest` or `IHeaderDictionary` (a validator that reads the origin where qlcheck cannot see,
// plan 43 D1). A condition also holds one when it reads a local initialized with such a check, one step only (D2). When the same function also sets `Access-Control-Allow-Credentials` to the
// constant "true" (case ignored), "*" gets the message that browsers refuse the pair, and the echo the credentials
// message. Finding on the value.
internal static class CorsHeaderWrites
{
    private const string OriginHeader = "Access-Control-Allow-Origin";

    private const string OriginProperty = "AccessControlAllowOrigin";

    private const string CredentialsHeader = "Access-Control-Allow-Credentials";

    private const string CredentialsProperty = "AccessControlAllowCredentials";

    private const string RequestOrigin = "Origin";

    private const string AnyOrigin = "*";

    private const string True = "true";

    private const string ToStringMethod = "ToString";

    private const string StringValuesType = "Microsoft.Extensions.Primitives.StringValues";

    private static readonly string[] FrameworkNamespaces = ["System", "Microsoft"];

    private static readonly string[] RequestTypes = ["Microsoft.AspNetCore.Http.HttpContext", "Microsoft.AspNetCore.Http.HttpRequest", "Microsoft.AspNetCore.Http.IHeaderDictionary"];

    private static readonly HashSet<string> EmptyTests = new(StringComparer.Ordinal) { "IsNullOrEmpty", "IsNullOrWhiteSpace" };

    // `Count` on `StringValues`; `Length` on the string it converts to.
    private static readonly HashSet<string> Sizes = new(StringComparer.Ordinal) { "Count", "Length" };

    public static void Apply(WalkContext ctx, string id)
    {
        var withCredentials = HeaderWrites.Values(ctx, CredentialsHeader, CredentialsProperty)
            .Where(write => ctx.Model.GetConstantValue(write.Value).Value is string value && value.Equals(True, StringComparison.OrdinalIgnoreCase))
            .Select(write => ObjectSetup.Function(write.Write))
            .ToHashSet();
        foreach (var (write, value) in HeaderWrites.Values(ctx, OriginHeader, OriginProperty))
        {
            var credentials = withCredentials.Contains(ObjectSetup.Function(write));
            if (ctx.Model.GetConstantValue(value) is { HasValue: true, Value: AnyOrigin })
            {
                Report(ctx, id, value, credentials ? CorsPattern.WildcardCredentialsMessage : null);
                continue;
            }

            if (IsUncheckedEcho(ctx.Model, write, value))
            {
                Report(ctx, id, value, credentials ? CorsPattern.CredentialsMessage : null);
            }
        }
    }

    private static void Report(WalkContext ctx, string id, ExpressionSyntax value, string? message)
    {
        if (message is null)
        {
            ctx.Report(id, value);
            return;
        }

        ctx.ReportCustom(id, value, message);
    }

    private static bool IsUncheckedEcho(SemanticModel model, SyntaxNode write, ExpressionSyntax value)
    {
        var echoed = Unwrap(value);
        var function = ObjectSetup.Function(write);
        if (IsOriginRead(model, echoed))
        {
            return !IsChecked(model, function, local: null);
        }

        return OriginLocal(model, echoed) is var (local, declarator)
            && !LocalFacts.WrittenBetween(model, local, declarator, write)
            && !IsChecked(model, function, local);
    }

    // The local an expression reads, when its declaration initializes it from an `Origin` read.
    private static (ILocalSymbol Local, VariableDeclaratorSyntax Declarator)? OriginLocal(SemanticModel model, ExpressionSyntax expression)
    {
        if (model.GetSymbolInfo(expression).Symbol is not ILocalSymbol { DeclaringSyntaxReferences: [var reference] } local)
        {
            return null;
        }

        return reference.GetSyntax() is VariableDeclaratorSyntax { Initializer.Value: var initializer } declarator && IsOriginRead(model, Unwrap(initializer))
            ? (local, declarator)
            : null;
    }

    // A condition of the function holds an origin check, or reads a local initialized with one.
    private static bool IsChecked(SemanticModel model, SyntaxNode function, ILocalSymbol? local) =>
        Conditions(function).Any(condition => HoldsCheck(model, condition, local) || HoldsCheckLocal(model, function, condition, local));

    // The local or an `Origin` read appears other than as a null or empty test, or a validator is handed the request.
    private static bool HoldsCheck(SemanticModel model, SyntaxNode node, ILocalSymbol? local) =>
        node.DescendantNodesAndSelf().OfType<ExpressionSyntax>().Any(expression =>
            IsOrigin(model, expression, local) && !IsEmptyTest(model, Outer(expression))
            || expression is InvocationExpressionSyntax invocation && IsValidator(model, invocation));

    // The condition reads a local of the function, other than a copy of the origin, whose initializer holds a check.
    private static bool HoldsCheckLocal(SemanticModel model, SyntaxNode function, SyntaxNode condition, ILocalSymbol? local) =>
        condition.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>()
            .Select(name => model.GetSymbolInfo(name).Symbol)
            .OfType<ILocalSymbol>()
            .Distinct<ILocalSymbol>(SymbolEqualityComparer.Default)
            .Any(read => read.DeclaringSyntaxReferences is [var reference]
                && reference.GetSyntax() is VariableDeclaratorSyntax { Initializer.Value: var initializer } declarator
                && function.Span.Contains(declarator.Span)
                && !IsOrigin(model, Unwrap(initializer), local)
                && HoldsCheck(model, initializer, local));

    // An `Origin` read, or a read of the local that holds one.
    private static bool IsOrigin(SemanticModel model, ExpressionSyntax expression, ILocalSymbol? local) =>
        IsOriginRead(model, expression)
        || (local is not null && expression is IdentifierNameSyntax && SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(expression).Symbol, local));

    // A call to a method of the user's, not the framework's, with an argument (an extension's `this` included) typed as
    // the request, its context or its headers.
    private static bool IsValidator(SemanticModel model, InvocationExpressionSyntax invocation) =>
        model.GetOperation(invocation) is IInvocationOperation { TargetMethod.ContainingNamespace: var ns } call
        && !FrameworkNamespaces.Contains(ns.ToDisplayString().Split('.')[0], StringComparer.Ordinal)
        && call.Arguments.Any(argument => ValueTrace.Unwrapped(argument.Value).Type is { } type && Array.Exists(RequestTypes, name => Symbols.Is(type, name)));

    private static IEnumerable<SyntaxNode> Conditions(SyntaxNode function)
    {
        foreach (var node in function.DescendantNodes())
        {
            SyntaxNode? condition = node switch
            {
                IfStatementSyntax statement => statement.Condition,
                ConditionalExpressionSyntax conditional => conditional.Condition,
                WhileStatementSyntax loop => loop.Condition,
                DoStatementSyntax loop => loop.Condition,
                ForStatementSyntax { Condition: { } loopCondition } => loopCondition,
                SwitchStatementSyntax statement => statement.Expression,
                SwitchExpressionSyntax expression => expression.GoverningExpression,
                WhenClauseSyntax clause => clause.Condition,
                IsPatternExpressionSyntax pattern => pattern,
                BinaryExpressionSyntax binary when binary.IsKind(SyntaxKind.LogicalAndExpression) || binary.IsKind(SyntaxKind.LogicalOrExpression) => binary,
                _ => null,
            };
            if (condition is not null)
            {
                yield return condition;
            }
        }
    }

    private static bool IsEmptyTest(SemanticModel model, ExpressionSyntax expression) =>
        expression.Parent switch
        {
            ArgumentSyntax { Parent.Parent: InvocationExpressionSyntax invocation } =>
                model.GetSymbolInfo(invocation).Symbol is IMethodSymbol { ContainingType: var type } method
                && EmptyTests.Contains(method.Name)
                && (type.SpecialType == SpecialType.System_String || Symbols.QualifiedName(type) == StringValuesType),
            BinaryExpressionSyntax binary when binary.IsKind(SyntaxKind.EqualsExpression) || binary.IsKind(SyntaxKind.NotEqualsExpression) =>
                (binary.Left == expression ? binary.Right : binary.Left).IsKind(SyntaxKind.NullLiteralExpression),
            IsPatternExpressionSyntax { Pattern: var pattern } => pattern is ConstantPatternSyntax { Expression: LiteralExpressionSyntax { RawKind: (int)SyntaxKind.NullLiteralExpression } }
                or UnaryPatternSyntax { Pattern: ConstantPatternSyntax { Expression: LiteralExpressionSyntax { RawKind: (int)SyntaxKind.NullLiteralExpression } } },
            MemberAccessExpressionSyntax access => access.Expression == expression && Sizes.Contains(access.Name.Identifier.ValueText),
            _ => false,
        };

    private static bool IsOriginRead(SemanticModel model, ExpressionSyntax expression) => HeaderWrites.IsRead(model, expression, RequestOrigin, RequestOrigin);

    // The expression under parentheses, casts, `!` and `.ToString()`.
    private static ExpressionSyntax Unwrap(ExpressionSyntax expression) =>
        expression switch
        {
            ParenthesizedExpressionSyntax parenthesized => Unwrap(parenthesized.Expression),
            CastExpressionSyntax cast => Unwrap(cast.Expression),
            PostfixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.SuppressNullableWarningExpression } suppressed => Unwrap(suppressed.Operand),
            InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: ToStringMethod } access, ArgumentList.Arguments.Count: 0 } => Unwrap(access.Expression),
            _ => expression,
        };

    // The outermost expression that only wraps this one, as Unwrap peels it.
    private static ExpressionSyntax Outer(ExpressionSyntax expression)
    {
        var current = expression;
        while (true)
        {
            switch (current.Parent)
            {
                case ParenthesizedExpressionSyntax or CastExpressionSyntax or PostfixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.SuppressNullableWarningExpression }:
                    current = (ExpressionSyntax)current.Parent;
                    break;
                case MemberAccessExpressionSyntax { Name.Identifier.ValueText: ToStringMethod, Parent: InvocationExpressionSyntax { ArgumentList.Arguments.Count: 0 } invocation } access when access.Expression == current:
                    current = invocation;
                    break;
                default:
                    return current;
            }
        }
    }
}
