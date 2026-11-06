// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// An Azure Function entry point, a method marked `[Function]` (isolated worker) or `[FunctionName]` (in-process),
// whose body has no top-level try/catch, so a failure escapes to the host unhandled (plan 12).
internal static class AzureFunctionPattern
{
    private static readonly HashSet<string> EntryAttributes = new(StringComparer.Ordinal) { "Function", "FunctionName" };

    public static void ErrorHandling(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Nodes(SyntaxKind.MethodDeclaration))
        {
            var method = (MethodDeclarationSyntax)node;
            if (IsEntryPoint(method) && !HandlesErrors(method))
            {
                ctx.Report(id, method.Identifier);
            }
        }
    }

    private static bool IsEntryPoint(MethodDeclarationSyntax method) =>
        method.AttributeLists.SelectMany(list => list.Attributes).Any(attribute => EntryAttributes.Contains(Names.Attribute(attribute)));

    private static bool HandlesErrors(MethodDeclarationSyntax method) =>
        method.Body is { } body && body.Statements.Any(statement => statement is TryStatementSyntax { Catches.Count: > 0 });
}
