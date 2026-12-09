// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// hashcode-immutable (plan 27, D6): an `override int GetHashCode()` in a class or record (not a struct) whose body
// reads, through a name of `this` (bare, or after `this.`), an instance member of the type or a base that can change:
// a field that is not `readonly` or `const`, or an auto-property with a `set` accessor (`private set` included, `init`
// not). Fields the method assigns (a cached hash), computed properties and statics are skipped. Generated files are
// skipped. One Finding per method, on its identifier; the detail lists the members in order of first read. Where
// `init` does not compile (plan 36, D7), the message offers only `readonly`.
internal static class MutableHashCodePattern
{
    private const string GetHashCodeName = "GetHashCode";

    private const string BeforeInitMessage = "`GetHashCode` reads a member that can change after the object is created. If it changes while the object is in a `HashSet` or is a `Dictionary` key, the object can no longer be found. Make the members it reads `readonly`, or hash only members that never change.";

    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        var message = CSharpFeatures.Allow(ctx, CSharpFeatures.InitAccessor) ? ctx.Message(id) : BeforeInitMessage;
        foreach (var node in ctx.Nodes(SyntaxKind.MethodDeclaration))
        {
            var method = (MethodDeclarationSyntax)node;
            if (method.Identifier.ValueText == GetHashCodeName
                && ctx.Model.GetDeclaredSymbol(method) is { IsOverride: true, Parameters.IsEmpty: true, ContainingType.TypeKind: TypeKind.Class }
                && MutableReads(ctx.Model, method) is { Count: > 0 } members)
            {
                ctx.ReportCustom(id, method.Identifier, $"{message} It reads {string.Join(", ", members.Select(member => $"`{member}`"))}.");
            }
        }
    }

    private static List<string> MutableReads(SemanticModel model, MethodDeclarationSyntax method)
    {
        var assigned = method.DescendantNodes().OfType<AssignmentExpressionSyntax>()
            .Select(assignment => model.GetSymbolInfo(assignment.Left).Symbol)
            .OfType<ISymbol>()
            .ToHashSet(SymbolEqualityComparer.Default);
        return method.DescendantNodes().OfType<IdentifierNameSyntax>()
            .Where(IsOnThis)
            .Select(name => model.GetSymbolInfo(name).Symbol)
            .Where(symbol => symbol is { IsStatic: false } && !assigned.Contains(symbol) && IsMutable(symbol))
            .Select(symbol => symbol!.Name)
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }

    // A bare name, or the name after `this.`.
    private static bool IsOnThis(IdentifierNameSyntax name) =>
        name.Parent switch
        {
            MemberAccessExpressionSyntax access when access.Name == name => access.Expression is ThisExpressionSyntax,
            MemberBindingExpressionSyntax => false,
            _ => true,
        };

    private static bool IsMutable(ISymbol? symbol) =>
        symbol switch
        {
            IFieldSymbol field => !field.IsReadOnly && !field.IsConst && !field.IsImplicitlyDeclared,
            IPropertySymbol { SetMethod: { IsInitOnly: false }, DeclaringSyntaxReferences.IsEmpty: false } property => DataTypes.IsAutoProperty(property),
            _ => false,
        };
}
