// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// Whether an expression is part of a value being set rather than tested (plan 30). It climbs through parentheses,
// casts, the operands of `|`, the right side of `|=` and the branches of `?:`, and is true when it reaches the right
// side of an assignment, a variable or property initializer, an argument (not of `HasFlag`), a collection element, a
// `return` or an arrow or lambda body. Anything else on the way (`~`, `&`, `^`, `==`, `!=`, a pattern, a `case`
// label, a member access on it) makes it a test.
internal static class SetValues
{
    private const string HasFlagMethod = "HasFlag";

    public static bool IsSet(ExpressionSyntax expression)
    {
        SyntaxNode current = expression;
        while (current.Parent is { } parent)
        {
            switch (Step(parent, current))
            {
                case Climb.Up:
                    current = parent;
                    break;
                case Climb.Set:
                    return true;
                default:
                    return false;
            }
        }

        return false;
    }

    private static Climb Step(SyntaxNode parent, SyntaxNode child) =>
        parent switch
        {
            ParenthesizedExpressionSyntax or CastExpressionSyntax => Climb.Up,
            BinaryExpressionSyntax binary when binary.IsKind(SyntaxKind.BitwiseOrExpression) => Climb.Up,
            ConditionalExpressionSyntax conditional => conditional.Condition == child ? Climb.Test : Climb.Up,
            AssignmentExpressionSyntax assignment => Assigned(assignment, child),
            ArgumentSyntax argument => IsHasFlagArgument(argument) ? Climb.Test : Climb.Set,
            EqualsValueClauseSyntax or ReturnStatementSyntax or ArrowExpressionClauseSyntax or InitializerExpressionSyntax => Climb.Set,
            AnonymousFunctionExpressionSyntax function => function.ExpressionBody == child ? Climb.Set : Climb.Test,
            _ => Climb.Test,
        };

    private static Climb Assigned(AssignmentExpressionSyntax assignment, SyntaxNode child)
    {
        if (assignment.Right != child)
        {
            return Climb.Test;
        }

        return assignment.Kind() is SyntaxKind.SimpleAssignmentExpression or SyntaxKind.OrAssignmentExpression ? Climb.Set : Climb.Test;
    }

    private static bool IsHasFlagArgument(ArgumentSyntax argument) =>
        argument.Parent?.Parent is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: HasFlagMethod } };

    private enum Climb
    {
        Up,
        Set,
        Test,
    }
}
