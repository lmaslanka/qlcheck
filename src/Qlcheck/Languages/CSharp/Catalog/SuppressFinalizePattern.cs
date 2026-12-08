// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// suppress-finalize-needs-destructor (plan 27): `System.GC.SuppressFinalize(this)` where the nearest enclosing type is
// sealed (a sealed class or record on any part, or a struct) and neither it nor a base type other than `object`, in
// source or metadata, has a finalizer. The complement of disposable-pattern, which never asks a sealed class without
// a finalizer for the call. Generated files are skipped. Finding on the invocation; no replacement.
internal static class SuppressFinalizePattern
{
    private const string GcType = "System.GC";

    private const string SuppressFinalize = "SuppressFinalize";

    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        foreach (var node in ctx.Nodes(SyntaxKind.InvocationExpression))
        {
            var invocation = (InvocationExpressionSyntax)node;
            if (IsSuppressThis(ctx.Model, invocation)
                && invocation.Ancestors().OfType<TypeDeclarationSyntax>().FirstOrDefault() is { } owner
                && ctx.Model.GetDeclaredSymbol(owner) is { } type
                && HasNothingToSuppress(type))
            {
                ctx.Report(id, invocation);
            }
        }
    }

    private static bool IsSuppressThis(SemanticModel model, InvocationExpressionSyntax invocation) =>
        invocation.ArgumentList.Arguments is [var argument]
        && Shapes.Unwrapped(argument.Expression) is ThisExpressionSyntax
        && model.GetSymbolInfo(invocation).Symbol is IMethodSymbol { Name: SuppressFinalize } method
        && Symbols.QualifiedName(method.ContainingType) == GcType;

    private static bool HasNothingToSuppress(INamedTypeSymbol type) =>
        (type.TypeKind == TypeKind.Struct || type.IsSealed) && !HasFinalizer(type);

    private static bool HasFinalizer(INamedTypeSymbol type)
    {
        for (var current = type; current is { SpecialType: not SpecialType.System_Object }; current = current.BaseType)
        {
            if (current.GetMembers(WellKnownMemberNames.DestructorName).Any(member => member is IMethodSymbol { MethodKind: MethodKind.Destructor }))
            {
                return true;
            }
        }

        return false;
    }
}
