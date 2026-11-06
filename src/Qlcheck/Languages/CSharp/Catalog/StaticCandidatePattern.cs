// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// Like CA1822: a method, or a property with bodies, that never touches `this`, explicitly, implicitly or through a
// primary constructor parameter (plan 12).
// Skipped: members other assemblies can call (making them static breaks callers), virtual, abstract, override and
// interface members, members with attributes (tests, actions, serialization), public members of controllers,
// partial and extern methods, and bodies that are empty or only throw.
internal static class StaticCandidatePattern
{
    private const string ControllerSuffix = "Controller";

    public static void Apply(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Tree.GetRoot().DescendantNodes())
        {
            var (name, bodies) = node switch
            {
                MethodDeclarationSyntax method when method.AttributeLists.Count == 0 && !method.Modifiers.Any(SyntaxKind.PartialKeyword) =>
                    (method.Identifier, Bodies(method.Body, method.ExpressionBody)),
                PropertyDeclarationSyntax property when property.AttributeLists.Count == 0 => (property.Identifier, PropertyBodies(property)),
                _ => (default, []),
            };
            if (bodies.Count == 0 || bodies.All(DoesNothing)
                || ctx.Model.GetDeclaredSymbol(node) is not { IsStatic: false } symbol
                || IsDictated(symbol)
                || bodies.Any(body => UsesInstance(ctx, body)))
            {
                continue;
            }

            ctx.Report(id, name, "Make it `static`.");
        }
    }

    private static List<SyntaxNode> Bodies(params SyntaxNode?[] bodies) =>
        bodies.OfType<SyntaxNode>().ToList();

    // An auto-property's accessors have no bodies and store instance data; any accessor without a body excludes it.
    private static List<SyntaxNode> PropertyBodies(PropertyDeclarationSyntax property)
    {
        if (property.ExpressionBody is { } arrow)
        {
            return [arrow];
        }

        var accessors = property.AccessorList?.Accessors ?? [];
        var bodies = Bodies([.. accessors.Select(accessor => (SyntaxNode?)accessor.Body ?? accessor.ExpressionBody)]);
        return bodies.Count == accessors.Count ? bodies : [];
    }

    private static bool IsDictated(ISymbol symbol) =>
        symbol.IsVirtual || symbol.IsAbstract || symbol.IsOverride || symbol.IsExtern
        || symbol.ContainingType.TypeKind == TypeKind.Interface
        || Symbols.IsVisibleOutsideAssembly(symbol)
        || (symbol.DeclaredAccessibility == Accessibility.Public && symbol.ContainingType.Name.EndsWith(ControllerSuffix, StringComparison.Ordinal))
        || symbol is IMethodSymbol { ExplicitInterfaceImplementations.IsEmpty: false }
        || symbol is IPropertySymbol { ExplicitInterfaceImplementations.IsEmpty: false }
        || symbol.ContainingType.AllInterfaces
            .SelectMany(item => item.GetMembers(symbol.Name))
            .Any(member => SymbolEqualityComparer.Default.Equals(symbol.ContainingType.FindImplementationForInterfaceMember(member), symbol));

    private static bool DoesNothing(SyntaxNode body) =>
        body switch
        {
            BlockSyntax { Statements: [] } => true,
            BlockSyntax { Statements: [ThrowStatementSyntax] } => true,
            ArrowExpressionClauseSyntax { Expression: ThrowExpressionSyntax } => true,
            _ => false,
        };

    // `this`, explicit or implicit, or a primary constructor parameter, which is instance state too.
    private static bool UsesInstance(WalkContext ctx, SyntaxNode body) =>
        body.DescendantNodesAndSelf().Any(node => node is ThisExpressionSyntax or BaseExpressionSyntax)
        || (ctx.Model.GetOperation(body) is { } operation
            && operation.DescendantsAndSelf().Any(child => child
                is IInstanceReferenceOperation { ReferenceKind: InstanceReferenceKind.ContainingTypeInstance }
                or IParameterReferenceOperation { Parameter.ContainingSymbol: IMethodSymbol { MethodKind: MethodKind.Constructor } }));
}
