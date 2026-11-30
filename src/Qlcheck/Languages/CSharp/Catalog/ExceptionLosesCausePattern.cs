// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// exception-loses-cause (plan 17): a `throw new X(...)` in a catch block, in the same function as the catch, whose
// arguments pass on no exception, so the caught exception's type, message and stack trace are lost. The thrown type
// must be able to take a cause, or be declared in source where one can be added (D2). Catches with no variable or no
// type count (D1); test files do not (D4). When the catch names its variable and a constructor with the current
// parameters plus an Exception exists, the replacement appends the variable (D3).
internal static class ExceptionLosesCausePattern
{
    private const string ExceptionType = "System.Exception";

    public static void Apply(WalkContext ctx, string id)
    {
        if (ctx.IsTestFile)
        {
            return;
        }

        foreach (var node in ctx.Nodes(SyntaxKind.ThrowStatement).Concat(ctx.Nodes(SyntaxKind.ThrowExpression)))
        {
            if (LostCause(ctx, node) is not var (creation, handler, constructor))
            {
                continue;
            }

            var variable = handler.Declaration?.Identifier.ValueText;
            var message = $"{ctx.Message(id)}{Detail(ctx, handler, creation)}";
            ctx.ReportCustom(id, creation, message, string.IsNullOrEmpty(variable) ? null : Replacement(ctx, creation, constructor, variable));
        }
    }

    // The thrown creation, its catch and its constructor, when the throw drops the caught exception.
    private static (BaseObjectCreationExpressionSyntax Creation, CatchClauseSyntax Handler, IMethodSymbol Constructor)? LostCause(WalkContext ctx, SyntaxNode node)
    {
        if (Thrown(node) is not BaseObjectCreationExpressionSyntax creation
            || EnclosingCatch(node) is not { } handler
            || ctx.Model.GetSymbolInfo(creation).Symbol is not IMethodSymbol constructor)
        {
            return null;
        }

        var type = constructor.ContainingType;
        return Symbols.Is(type, ExceptionType) && !PassesAnException(ctx, creation) && CanTakeCause(ctx, creation, type)
            ? (creation, handler, constructor)
            : null;
    }

    private static ExpressionSyntax? Thrown(SyntaxNode node) =>
        node switch
        {
            ThrowStatementSyntax statement => statement.Expression,
            ThrowExpressionSyntax expression => expression.Expression,
            _ => null,
        };

    // The catch whose block holds the throw, unless a lambda, local function or member lies between them.
    private static CatchClauseSyntax? EnclosingCatch(SyntaxNode node) =>
        node.Ancestors().FirstOrDefault(ancestor => ancestor is CatchClauseSyntax or AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax or MemberDeclarationSyntax) is CatchClauseSyntax handler
        && handler.Block.Span.Contains(node.Span)
            ? handler
            : null;

    private static bool PassesAnException(WalkContext ctx, BaseObjectCreationExpressionSyntax creation) =>
        creation.ArgumentList?.Arguments.Any(argument => Symbols.Is(ctx.Model.GetTypeInfo(argument.Expression).Type, ExceptionType)) ?? false;

    // An accessible constructor takes an Exception, or the type is declared in source, where one can be added.
    private static bool CanTakeCause(WalkContext ctx, SyntaxNode creation, INamedTypeSymbol type) =>
        type.Locations.Any(location => location.IsInSource)
        || type.InstanceConstructors.Any(constructor => ctx.Model.IsAccessible(creation.SpanStart, constructor)
            && constructor.Parameters.Any(parameter => Symbols.Is(parameter.Type, ExceptionType)));

    // " It copies `ex.Message` ..." when an argument reads a member of the caught variable.
    private static string Detail(WalkContext ctx, CatchClauseSyntax handler, BaseObjectCreationExpressionSyntax creation)
    {
        if (handler.Declaration is null || ctx.Model.GetDeclaredSymbol(handler.Declaration) is not ILocalSymbol caught)
        {
            return string.Empty;
        }

        var copied = creation.ArgumentList?.Arguments
            .SelectMany(argument => argument.DescendantNodesAndSelf())
            .OfType<MemberAccessExpressionSyntax>()
            .FirstOrDefault(access => SymbolEqualityComparer.Default.Equals(ctx.Model.GetSymbolInfo(access.Expression).Symbol, caught));
        return copied is null ? string.Empty : $" It copies `{copied}` but drops the exception's type and stack trace.";
    }

    // The creation with the caught variable appended, when a constructor takes the current parameters plus one
    // Exception; otherwise null.
    private static string? Replacement(WalkContext ctx, BaseObjectCreationExpressionSyntax creation, IMethodSymbol constructor, string variable)
    {
        if (creation.ArgumentList is not { } arguments
            || arguments.Arguments.Count != constructor.Parameters.Length
            || arguments.Arguments.Any(argument => argument.NameColon is not null))
        {
            return null;
        }

        var current = constructor.Parameters.Select(parameter => parameter.Type).ToList();
        var fits = constructor.ContainingType.InstanceConstructors.Any(candidate =>
            ctx.Model.IsAccessible(creation.SpanStart, candidate)
            && candidate.Parameters.Length == current.Count + 1
            && Symbols.QualifiedName(candidate.Parameters[^1].Type) == ExceptionType
            && candidate.Parameters.Take(current.Count).Select(parameter => parameter.Type).SequenceEqual(current, SymbolEqualityComparer.Default));
        if (!fits)
        {
            return null;
        }

        var text = creation.ToString();
        var insertAt = arguments.CloseParenToken.SpanStart - creation.SpanStart;
        return text.Insert(insertAt, current.Count == 0 ? variable : $", {variable}");
    }
}
