// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// lookup-silent-fallback (plan 20): a null test of an OrDefault lookup result (`Lookups.Result`: the call, awaited, or
// through a local), `x is null` / `x == null`, or `x is not null` / `x != null` with an `else`, whose null branch only
// absorbs the miss. Every statement in it is a log call (`LogCalls`), `continue`, `break` or a plain `return;` (D9),
// a `return` of `null`, `default` or an empty value, or an assignment of a substitute (no calls) to the tested local; an empty end falls
// through. At least one of them must be a log or such a return. Left out (D2): `return null;` alone in a function
// whose return type is annotated nullable, and a substitute with no log; and (D8) a bare `continue`, `break` or
// `return;` with no log, which is how code skips what an optional lookup does not find. Finding on the null test, no
// replacement: the message asks the agent to check with the user. Test files are skipped, as for plan 18's lookup
// rows.
internal static class LookupSilentFallbackPattern
{
    private static readonly HashSet<string> EmptyFactories = new(StringComparer.Ordinal)
    {
        "System.Array.Empty", "System.Linq.Enumerable.Empty",
    };

    private static readonly HashSet<string> TaskFactories = new(StringComparer.Ordinal)
    {
        "System.Threading.Tasks.Task.FromResult", "System.Threading.Tasks.ValueTask.FromResult",
    };

    private const string EnumerableInterface = "System.Collections.IEnumerable";

    private enum Quiet
    {
        Other,
        Signal,
        Jump,
        Substitute,
    }

    public static void Apply(WalkContext ctx, string id)
    {
        if (ctx.IsTestFile)
        {
            return;
        }

        foreach (var node in ctx.Nodes(SyntaxKind.IfStatement))
        {
            var ifStatement = (IfStatementSyntax)node;
            if (NullBranch(ifStatement) is not ({ } tested, { } branch)
                || Lookups.Result(ctx.Model, tested) is null)
            {
                continue;
            }

            var statements = branch is BlockSyntax block ? block.Statements.ToList() : [branch];
            var kinds = statements.Select(statement => Classify(ctx.Model, statement, tested)).ToList();
            if (kinds.Contains(Quiet.Other) || !kinds.Contains(Quiet.Signal) || PassesNullOn(ctx.Model, statements))
            {
                continue;
            }

            ctx.Report(id, ifStatement.Condition);
        }
    }

    // The tested value and the branch that runs when it is null.
    private static (ExpressionSyntax? Tested, StatementSyntax? Branch) NullBranch(IfStatementSyntax ifStatement)
    {
        var condition = Unwrapped(ifStatement.Condition);
        if (NullTested(condition, negated: false) is { } tested)
        {
            return (tested, ifStatement.Statement);
        }

        return ifStatement.Else is { } otherwise && NullTested(condition, negated: true) is { } notNull
            ? (notNull, otherwise.Statement)
            : (null, null);
    }

    // `x` in `x is null`, `x == null`, `null == x`; or, negated, `x is not null`, `x != null`, `null != x`.
    private static ExpressionSyntax? NullTested(ExpressionSyntax condition, bool negated)
    {
        var comparison = negated ? SyntaxKind.NotEqualsExpression : SyntaxKind.EqualsExpression;
        return condition switch
        {
            IsPatternExpressionSyntax { Pattern: ConstantPatternSyntax { Expression: var constant } } test
                when !negated && IsNull(constant) => test.Expression,
            IsPatternExpressionSyntax { Pattern: UnaryPatternSyntax { RawKind: (int)SyntaxKind.NotPattern, Pattern: ConstantPatternSyntax { Expression: var constant } } } test
                when negated && IsNull(constant) => test.Expression,
            BinaryExpressionSyntax binary when binary.IsKind(comparison) && IsNull(binary.Right) => binary.Left,
            BinaryExpressionSyntax binary when binary.IsKind(comparison) && IsNull(binary.Left) => binary.Right,
            _ => null,
        };
    }

    private static Quiet Classify(SemanticModel model, StatementSyntax statement, ExpressionSyntax tested) =>
        statement switch
        {
            ExpressionStatementSyntax { Expression: InvocationExpressionSyntax call } when LogCalls.Is(model, call) => Quiet.Signal,
            ContinueStatementSyntax or BreakStatementSyntax or ReturnStatementSyntax { Expression: null } => Quiet.Jump,
            ReturnStatementSyntax { Expression: { } value } when IsEmpty(model, value) => Quiet.Signal,
            ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax assignment } when IsSubstitute(model, assignment, tested) => Quiet.Substitute,
            _ => Quiet.Other,
        };

    // `x = value` or `x ??= value` on the tested local, where the value makes no calls.
    private static bool IsSubstitute(SemanticModel model, AssignmentExpressionSyntax assignment, ExpressionSyntax tested) =>
        assignment.Kind() is SyntaxKind.SimpleAssignmentExpression or SyntaxKind.CoalesceAssignmentExpression
        && Unwrapped(tested) is IdentifierNameSyntax
        && model.GetSymbolInfo(assignment.Left).Symbol is ILocalSymbol local
        && SymbolEqualityComparer.Default.Equals(local, model.GetSymbolInfo(Unwrapped(tested)).Symbol)
        && !assignment.Right.DescendantNodesAndSelf().OfType<InvocationExpressionSyntax>().Any();

    // `null`, `default`, `""`, `string.Empty`, `[]`, `Array.Empty<T>()`, `Enumerable.Empty<T>()`, a new collection with
    // no arguments or elements, or `Task.FromResult` of one of these.
    private static bool IsEmpty(SemanticModel model, ExpressionSyntax expression)
    {
        var value = Unwrapped(expression);
        return value switch
        {
            LiteralExpressionSyntax literal => literal.Kind() is SyntaxKind.NullLiteralExpression or SyntaxKind.DefaultLiteralExpression
                || (literal.IsKind(SyntaxKind.StringLiteralExpression) && literal.Token.ValueText.Length == 0),
            DefaultExpressionSyntax => true,
            CollectionExpressionSyntax collection => collection.Elements.Count == 0,
            BaseObjectCreationExpressionSyntax creation => IsNewEmptyCollection(model, creation),
            MemberAccessExpressionSyntax => model.GetSymbolInfo(value).Symbol is IFieldSymbol { Name: nameof(string.Empty), ContainingType.SpecialType: SpecialType.System_String },
            InvocationExpressionSyntax call => IsEmptyCall(model, call),
            _ => false,
        };
    }

    private static bool IsNewEmptyCollection(SemanticModel model, BaseObjectCreationExpressionSyntax creation) =>
        creation.ArgumentList is null or { Arguments.Count: 0 }
        && creation.Initializer is null or { Expressions.Count: 0 }
        && model.GetTypeInfo(creation).Type is { SpecialType: not SpecialType.System_String } type
        && Symbols.Is(type, EnumerableInterface);

    private static bool IsEmptyCall(SemanticModel model, InvocationExpressionSyntax call)
    {
        if (model.GetSymbolInfo(call).Symbol is not IMethodSymbol method)
        {
            return false;
        }

        var name = $"{Symbols.QualifiedName(method.ContainingType)}.{method.Name}";
        return EmptyFactories.Contains(name)
            || (TaskFactories.Contains(name) && call.ArgumentList.Arguments is [var argument] && IsEmpty(model, argument.Expression));
    }

    // The branch is `return null;` or `return default;` alone, in a function whose return type says it can be null:
    // an optional lookup passed on to a caller who can see it (D2).
    private static bool PassesNullOn(SemanticModel model, List<StatementSyntax> statements) =>
        statements is [ReturnStatementSyntax { Expression: LiteralExpressionSyntax literal } only]
        && literal.Kind() is SyntaxKind.NullLiteralExpression or SyntaxKind.DefaultLiteralExpression
        && ReturnType(model, only) is { } type
        && (type.NullableAnnotation == NullableAnnotation.Annotated || type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T);

    // The type a `return` in this function gives back: the declared return type, or `T` of an async `Task<T>`.
    private static ITypeSymbol? ReturnType(SemanticModel model, SyntaxNode statement)
    {
        var function = statement.Ancestors().FirstOrDefault(ancestor => ancestor is BaseMethodDeclarationSyntax or LocalFunctionStatementSyntax or AnonymousFunctionExpressionSyntax or AccessorDeclarationSyntax);
        var symbol = function switch
        {
            null => null,
            AnonymousFunctionExpressionSyntax lambda => model.GetSymbolInfo(lambda).Symbol,
            _ => model.GetDeclaredSymbol(function),
        };
        return symbol is IMethodSymbol { IsAsync: true, ReturnType: INamedTypeSymbol { TypeArguments: [var result] } }
            ? result
            : (symbol as IMethodSymbol)?.ReturnType;
    }

    private static bool IsNull(ExpressionSyntax expression) => expression.IsKind(SyntaxKind.NullLiteralExpression);

    private static ExpressionSyntax Unwrapped(ExpressionSyntax expression) =>
        expression switch
        {
            ParenthesizedExpressionSyntax parenthesized => Unwrapped(parenthesized.Expression),
            PostfixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.SuppressNullableWarningExpression } suppressed => Unwrapped(suppressed.Operand),
            _ => expression,
        };
}
