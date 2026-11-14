// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// Rows about exception types and catching or throwing exceptions (plan 13 split them out of Patterns).
internal static class ExceptionPatterns
{
    internal const string ExceptionName = "Exception";

    private const string NullReferenceName = "NullReferenceException";

    private const string NotImplementedName = "NotImplementedException";

    public static void CatchException(WalkContext ctx, string id) => CatchNamed(ctx, id, ExceptionName);

    public static void CatchNull(WalkContext ctx, string id) => CatchNamed(ctx, id, NullReferenceName);

    public static void ThrowException(WalkContext ctx, string id) => ThrowNamed(ctx, id, ExceptionName);

    public static void ThrowNotImplemented(WalkContext ctx, string id) =>
        ThrowNamed(ctx, id, NotImplementedName);

    public static void ExceptionNameExtends(WalkContext ctx, string id)
    {
        foreach (var node in ExceptionNamedTypes(ctx))
        {
            var baseType = TypeFacts.BaseType(node);
            if (baseType.Length == 0 || !baseType.EndsWith(ExceptionName, StringComparison.Ordinal))
            {
                ctx.Report(id, node);
            }
        }
    }

    // An exception type another assembly cannot reach, so cannot catch by type (plan 08).
    public static void ExceptionPublic(WalkContext ctx, string id)
    {
        foreach (var node in ExceptionNamedTypes(ctx))
        {
            if (!Symbols.IsVisibleOutsideAssembly(ctx, node))
            {
                ctx.Report(id, node);
            }
        }
    }

    public static void ExceptionStandardConstructors(WalkContext ctx, string id)
    {
        foreach (var node in ExceptionNamedTypes(ctx))
        {
            if (MissingStandardConstructors(node))
            {
                ctx.Report(id, node);
            }
        }
    }

    public static void ThrowCreatedException(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.ObjectCreationExpression).Concat(
            ctx.Nodes(SyntaxKind.ImplicitObjectCreationExpression)))
        {
            if (node.Parent is not ExpressionStatementSyntax)
            {
                continue;
            }

            if (IsExceptionCreation(ctx, node))
            {
                ctx.Report(id, node);
            }
        }
    }

    public static void BareRethrow(WalkContext ctx, string id) =>
        KindMatch.Where(ctx, id, SyntaxKind.ThrowStatement, CatchFacts.BareRethrow);

    public static void CatchOnlyRethrow(WalkContext ctx, string id) =>
        KindMatch.Where(ctx, id, SyntaxKind.CatchClause, CatchFacts.Rethrows);

    public static void MissingExceptionSuffix(WalkContext ctx, string id) =>
        MissingSuffix(ctx, id, ExceptionName);

    private static void CatchNamed(WalkContext ctx, string id, string name)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.CatchClause))
        {
            if (node is CatchClauseSyntax { Filter: not null })
            {
                continue;
            }

            if (CatchFacts.CatchType(node) == name)
            {
                ctx.Report(id, node);
            }
        }
    }

    private static void ThrowNamed(WalkContext ctx, string id, string name)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.ThrowStatement))
        {
            if (CatchFacts.ThrownType(node) == name)
            {
                ctx.Report(id, node);
            }
        }
    }

    private static IEnumerable<SyntaxNode> ExceptionNamedTypes(WalkContext ctx) =>
        ctx.Nodes(SyntaxKind.ClassDeclaration)
            .Concat(ctx.Nodes(SyntaxKind.RecordDeclaration))
            .Where(node => TypeFacts.EndsWith(node, ExceptionName));

    private static bool MissingStandardConstructors(SyntaxNode node)
    {
        var constructors = node.ChildNodes().OfType<ConstructorDeclarationSyntax>().ToList();
        var hasParameterless = constructors.Exists(ctor => ctor.ParameterList.Parameters.Count == 0);
        var hasMessage = constructors.Exists(ctor =>
            ctor.ParameterList.Parameters.Count == 1
            && IsStringParameter(ctor.ParameterList.Parameters[0]));
        var hasMessageAndInner = constructors.Exists(ctor =>
            ctor.ParameterList.Parameters.Count == 2
            && IsStringParameter(ctor.ParameterList.Parameters[0])
            && IsExceptionParameter(ctor.ParameterList.Parameters[1]));

        return !(hasParameterless && hasMessage && hasMessageAndInner);
    }

    private const string StringTypeName = "string";

    private static bool IsStringParameter(ParameterSyntax parameter) =>
        parameter.Type is not null && Names.TypeText(parameter.Type) == StringTypeName;

    private static bool IsExceptionParameter(ParameterSyntax parameter) =>
        parameter.Type is not null
        && Names.TypeText(parameter.Type).EndsWith(ExceptionName, StringComparison.Ordinal);

    private static bool IsExceptionCreation(WalkContext ctx, SyntaxNode creation)
    {
        var type = Symbols.TypeOf(ctx, creation);
        if (type is not null && type.TypeKind != TypeKind.Error)
        {
            return Symbols.DerivesFrom(type, ExceptionName);
        }

        return creation is ObjectCreationExpressionSyntax typed
            && Names.TypeText(typed.Type).EndsWith(ExceptionName, StringComparison.Ordinal);
    }

    private static void MissingSuffix(WalkContext ctx, string id, string suffix)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.ClassDeclaration))
        {
            if (TypeFacts.Extends(node, suffix) && !TypeFacts.EndsWith(node, suffix))
            {
                ctx.Report(id, node);
            }
        }
    }
}
