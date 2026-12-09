// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// dynamic-sql (plan 29, D2, D3, D5): the `sql` argument of EF Core's `FromSqlRaw`, `ExecuteSqlRaw`,
// `ExecuteSqlRawAsync` or `SqlQueryRaw` (by name when the call does not bind) that is an interpolated string, a `+`
// concatenation or a `string.Format` call, or a local initialized with one and not written before the call. A
// constant value (literals, `const` operands, constant interpolated strings) is not reported. Finding on the argument.
internal static class DynamicSqlPattern
{
    private const string SqlParameter = "sql";

    private const string StringFormat = "Format";

    private static readonly HashSet<string> RawMethods = new(StringComparer.Ordinal) { "FromSqlRaw", "ExecuteSqlRaw", "ExecuteSqlRawAsync", "SqlQueryRaw" };

    private static readonly HashSet<string> RawOwners = new(StringComparer.Ordinal)
    {
        "Microsoft.EntityFrameworkCore.RelationalQueryableExtensions", "Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions",
    };

    public static void Apply(WalkContext ctx, string id)
    {
        foreach (var invocation in ctx.Nodes(SyntaxKind.InvocationExpression).OfType<InvocationExpressionSyntax>())
        {
            if (SqlArgument(ctx.Model, invocation) is { } argument && IsBuilt(ctx.Model, argument, invocation))
            {
                ctx.Report(id, argument);
            }
        }
    }

    // The `sql` argument of a raw-SQL call: by parameter when the call binds, else the first argument (or `sql:`) of a
    // call named like one.
    private static ExpressionSyntax? SqlArgument(SemanticModel model, InvocationExpressionSyntax invocation)
    {
        if (model.GetOperation(invocation) is IInvocationOperation { TargetMethod: var method } operation)
        {
            return RawMethods.Contains(method.Name) && RawOwners.Contains(Symbols.QualifiedName(method.ContainingType))
                ? operation.Arguments.Where(argument => argument.Parameter?.Name == SqlParameter).Select(argument => argument.Syntax).OfType<ArgumentSyntax>().FirstOrDefault()?.Expression
                : null;
        }

        if (invocation.Expression is not MemberAccessExpressionSyntax { Name.Identifier.ValueText: var name } || !RawMethods.Contains(name))
        {
            return null;
        }

        var arguments = invocation.ArgumentList.Arguments;
        return (arguments.FirstOrDefault(argument => argument.NameColon?.Name.Identifier.ValueText == SqlParameter) ?? arguments.FirstOrDefault())?.Expression;
    }

    private static bool IsBuilt(SemanticModel model, ExpressionSyntax argument, InvocationExpressionSyntax call)
    {
        if (IsBuiltText(model, argument))
        {
            return true;
        }

        return Shapes.Unwrapped(argument) is IdentifierNameSyntax name
            && model.GetSymbolInfo(name).Symbol is ILocalSymbol local
            && local.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() is VariableDeclaratorSyntax { Initializer.Value: var initializer } declarator
            && IsBuiltText(model, initializer)
            && !LocalFacts.WrittenBetween(model, local, declarator, call);
    }

    // An interpolated string, a `+` concatenation or a `string.Format` call without a constant value.
    private static bool IsBuiltText(SemanticModel model, ExpressionSyntax expression)
    {
        var unwrapped = Shapes.Unwrapped(expression);
        if (model.GetConstantValue(unwrapped).HasValue)
        {
            return false;
        }

        return unwrapped is InterpolatedStringExpressionSyntax
            || unwrapped.IsKind(SyntaxKind.AddExpression)
            || (unwrapped is InvocationExpressionSyntax && model.GetSymbolInfo(unwrapped).Symbol is IMethodSymbol { Name: StringFormat, ContainingType.SpecialType: SpecialType.System_String });
    }

}
