// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// Every reference to a field or property inside its containing type, over all its parts (nested types included), each
// with the model of its tree and how it uses the member (plan 28, moved from UnreadPrivateFieldPattern). A name after
// `this.` is classified by the member access around it; a name after any other receiver by itself, so `other._f = 1`
// is a read, as unread-private-field has always counted it.
internal static class MemberReferences
{
    public static IEnumerable<MemberReference> Of(ISymbol member, Compilation compilation, SemanticModel? current = null)
    {
        foreach (var part in member.ContainingType.DeclaringSyntaxReferences)
        {
            var model = part.SyntaxTree == current?.SyntaxTree ? current : compilation.GetSemanticModel(part.SyntaxTree);
            var names = part.GetSyntax().DescendantNodes()
                .OfType<IdentifierNameSyntax>()
                .Where(name => name.Identifier.ValueText == member.Name);
            foreach (var name in names)
            {
                if (SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(name).Symbol?.OriginalDefinition, member.OriginalDefinition))
                {
                    yield return new MemberReference(name, model, Classify(name));
                }
            }
        }
    }

    private static MemberReferenceKind Classify(IdentifierNameSyntax name)
    {
        if (InNameOf(name))
        {
            return MemberReferenceKind.NameOf;
        }

        SyntaxNode target = name.Parent is MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax } member && member.Name == name ? member : name;
        return target.Parent switch
        {
            AssignmentExpressionSyntax assignment when assignment.Left == target => Assigned(assignment),
            PostfixUnaryExpressionSyntax or PrefixUnaryExpressionSyntax when IsIncrement(target.Parent) => Updated(target.Parent),
            ArgumentSyntax { Parent: TupleExpressionSyntax tuple } when IsDeconstructed(tuple) => MemberReferenceKind.Deconstruction,
            ArgumentSyntax argument => argument.RefKindKeyword.Kind() switch
            {
                SyntaxKind.OutKeyword => MemberReferenceKind.Out,
                SyntaxKind.RefKeyword => MemberReferenceKind.Ref,
                _ => MemberReferenceKind.Read,
            },
            _ => MemberReferenceKind.Read,
        };
    }

    private static MemberReferenceKind Assigned(AssignmentExpressionSyntax assignment) =>
        assignment.IsKind(SyntaxKind.SimpleAssignmentExpression) ? MemberReferenceKind.Write : Updated(assignment);

    private static MemberReferenceKind Updated(SyntaxNode update) =>
        update.Parent is ExpressionStatementSyntax ? MemberReferenceKind.StatementUpdate : MemberReferenceKind.ExpressionUpdate;

    private static bool IsIncrement(SyntaxNode node) =>
        node.Kind() is SyntaxKind.PostIncrementExpression or SyntaxKind.PostDecrementExpression
            or SyntaxKind.PreIncrementExpression or SyntaxKind.PreDecrementExpression;

    // The tuple, or a tuple it is nested in, is the left side of `=`.
    private static bool IsDeconstructed(TupleExpressionSyntax tuple)
    {
        SyntaxNode current = tuple;
        while (current.Parent is ArgumentSyntax { Parent: TupleExpressionSyntax outer })
        {
            current = outer;
        }

        return current.Parent is AssignmentExpressionSyntax assignment && assignment.Left == current;
    }

    private static bool InNameOf(IdentifierNameSyntax name) =>
        name.Parent is ArgumentSyntax { Parent.Parent: InvocationExpressionSyntax { Expression: IdentifierNameSyntax { Identifier.ValueText: "nameof" } } };
}
