// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// The members a created object gets (plan 30), as (name, value) pairs: from its object initializer and, when the
// creation initializes or is assigned to a local, from `local.Member = value` anywhere in the same function; or, for a
// stable receiver (identifiers, `this` and member accesses, plan 16), from `receiver.Member = value` in a function.
// Order is ignored: a later assignment counts as set. Another local the object is copied to is not followed.
internal static class ObjectSetup
{
    public static IReadOnlyList<(string Name, ExpressionSyntax Value)> Members(SemanticModel model, BaseObjectCreationExpressionSyntax creation)
    {
        var members = new List<(string Name, ExpressionSyntax Value)>();
        foreach (var assignment in creation.Initializer?.Expressions.OfType<AssignmentExpressionSyntax>() ?? [])
        {
            if (assignment is { Left: IdentifierNameSyntax name, RawKind: (int)SyntaxKind.SimpleAssignmentExpression })
            {
                members.Add((name.Identifier.ValueText, assignment.Right));
            }
        }

        if (Local(model, creation) is { } local)
        {
            members.AddRange(Assigned(Function(creation), receiver => model.GetSymbolInfo(receiver).Symbol is ILocalSymbol other && SymbolEqualityComparer.Default.Equals(other, local)));
        }

        return members;
    }

    public static IReadOnlyList<(string Name, ExpressionSyntax Value)> Members(SemanticModel model, ExpressionSyntax receiver, SyntaxNode function) =>
        IsStable(receiver)
            ? Assigned(function, candidate => IsSameReceiver(model, candidate, receiver)).ToList()
            : [];

    // The candidate names the same stable receiver: the same expression, rooted at the same symbol (plan 37).
    public static bool IsSameReceiver(SemanticModel model, ExpressionSyntax candidate, ExpressionSyntax receiver) =>
        IsStable(receiver) && SyntaxFactory.AreEquivalent(candidate, receiver) && SameRoot(model, candidate, receiver);

    // The local a creation initializes (`var o = new ...`) or is assigned to (`o = new ...`).
    private static ILocalSymbol? Local(SemanticModel model, BaseObjectCreationExpressionSyntax creation) =>
        creation.Parent switch
        {
            EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax declarator } => model.GetDeclaredSymbol(declarator) as ILocalSymbol,
            AssignmentExpressionSyntax { Left: IdentifierNameSyntax name } assignment when assignment.Right == creation => model.GetSymbolInfo(name).Symbol as ILocalSymbol,
            _ => null,
        };

    private static IEnumerable<(string Name, ExpressionSyntax Value)> Assigned(SyntaxNode function, Func<ExpressionSyntax, bool> isReceiver) =>
        function.DescendantNodes()
            .OfType<AssignmentExpressionSyntax>()
            .Where(assignment => assignment.IsKind(SyntaxKind.SimpleAssignmentExpression))
            .Where(assignment => assignment.Left is MemberAccessExpressionSyntax { Expression: var target } && isReceiver(target))
            .Select(assignment => (((MemberAccessExpressionSyntax)assignment.Left).Name.Identifier.ValueText, assignment.Right));

    // The function a node is in: a method, accessor, local function or lambda; the file for top-level code.
    public static SyntaxNode Function(SyntaxNode node) =>
        node.Ancestors().FirstOrDefault(ancestor => ancestor is BaseMethodDeclarationSyntax or AccessorDeclarationSyntax or LocalFunctionStatementSyntax or AnonymousFunctionExpressionSyntax)
        ?? node.SyntaxTree.GetRoot();

    private static bool IsStable(ExpressionSyntax receiver) =>
        receiver switch
        {
            IdentifierNameSyntax or ThisExpressionSyntax => true,
            MemberAccessExpressionSyntax access => IsStable(access.Expression),
            _ => false,
        };

    private static bool SameRoot(SemanticModel model, ExpressionSyntax left, ExpressionSyntax right) =>
        SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(Root(left)).Symbol, model.GetSymbolInfo(Root(right)).Symbol);

    private static ExpressionSyntax Root(ExpressionSyntax expression) =>
        expression is MemberAccessExpressionSyntax access ? Root(access.Expression) : expression;
}
