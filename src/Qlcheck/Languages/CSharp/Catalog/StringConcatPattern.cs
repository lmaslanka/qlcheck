// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Qlcheck.Languages.CSharp.Catalog;

internal static class StringConcatPattern
{
    private const string ConcatMethod = "Concat";

    private const int MinConcatArguments = 2;

    private const string StringKeyword = "string";

    private const string StringTypeName = "String";

    private const char QuoteChar = '"';

    public static void Apply(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Tree.GetRoot().DescendantNodes())
        {
            if (node is BinaryExpressionSyntax binary && IsConcatCandidate(binary))
            {
                ctx.ReportWith(id, binary, TryInterpolation(binary));
                continue;
            }

            if (node is InvocationExpressionSyntax invocation && IsConcatCallCandidate(invocation))
            {
                ctx.ReportWith(id, invocation, null);
            }
        }
    }

    private static bool IsConcatCandidate(BinaryExpressionSyntax binary) =>
        binary.IsKind(SyntaxKind.AddExpression)
        && IsStringConcat(binary)
        && IsOutermost(binary)
        && !IsIgnoredContext(binary)
        && !IsSqlConcat(binary)
        && !HasBraceLiteral(Parts(binary))
        && HasValuePart(Parts(binary));

    private static bool IsConcatCallCandidate(InvocationExpressionSyntax invocation) =>
        IsStringConcatCall(invocation)
        && !IsIgnoredContext(invocation)
        && !IsSqlConcatCall(invocation)
        && !HasBraceLiteral(invocation.ArgumentList.Arguments.Select(argument => argument.Expression))
        && HasValuePart(invocation.ArgumentList.Arguments.Select(argument => argument.Expression));

    // A part that is neither a string literal nor an interpolated string: without one there is no value to put in a
    // hole, and the concatenation only breaks a long string over lines (plan 14).
    private static bool HasValuePart(IEnumerable<ExpressionSyntax> parts) =>
        parts.Select(Unwrap).Any(part => !part.IsKind(SyntaxKind.StringLiteralExpression)
            && part is not InterpolatedStringExpressionSyntax);

    // An interpolated string would need every `{` and `}` of such a literal doubled, which reads worse than the
    // concatenation (plan 14).
    private static bool HasBraceLiteral(IEnumerable<ExpressionSyntax> parts) =>
        parts.Select(Unwrap).Any(part => part is LiteralExpressionSyntax literal
            && literal.IsKind(SyntaxKind.StringLiteralExpression)
            && literal.Token.ValueText.AsSpan().IndexOfAny('{', '}') >= 0);

    private static List<ExpressionSyntax> Parts(BinaryExpressionSyntax binary)
    {
        var parts = new List<ExpressionSyntax>();
        Flatten(binary, parts);
        return parts;
    }

    private static bool IsSqlConcat(BinaryExpressionSyntax binary)
    {
        foreach (var part in Parts(binary))
        {
            if (LooksLikeSql(Unwrap(part)))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsSqlConcatCall(InvocationExpressionSyntax invocation)
    {
        foreach (var arg in invocation.ArgumentList.Arguments)
        {
            if (LooksLikeSql(Unwrap(arg.Expression)))
            {
                return true;
            }
        }

        return false;
    }

    private static bool LooksLikeSql(ExpressionSyntax expression)
    {
        if (expression is LiteralExpressionSyntax literal
            && literal.IsKind(SyntaxKind.StringLiteralExpression))
        {
            return SqlText.LooksLikeSql(literal.Token.ValueText);
        }

        if (expression is InterpolatedStringExpressionSyntax interpolated)
        {
            return SqlText.LooksLikeSql(interpolated.ToFullString());
        }

        return false;
    }

    private static bool IsStringConcat(BinaryExpressionSyntax binary) =>
        IsStringy(binary.Left) || IsStringy(binary.Right);

    private static bool IsStringy(ExpressionSyntax expression)
    {
        expression = Unwrap(expression);
        if (expression.IsKind(SyntaxKind.StringLiteralExpression)
            || expression is InterpolatedStringExpressionSyntax)
        {
            return true;
        }

        return expression is BinaryExpressionSyntax binary
               && binary.IsKind(SyntaxKind.AddExpression)
               && IsStringConcat(binary);
    }

    private static bool IsOutermost(BinaryExpressionSyntax binary)
    {
        var parent = binary.Parent;
        while (parent is ParenthesizedExpressionSyntax paren)
        {
            parent = paren.Parent;
        }

        return parent is not BinaryExpressionSyntax parentAdd
               || !parentAdd.IsKind(SyntaxKind.AddExpression)
               || !IsStringConcat(parentAdd);
    }

    private static bool IsStringConcatCall(InvocationExpressionSyntax invocation)
    {
        if (GetInvokedName(invocation) != ConcatMethod || invocation.ArgumentList.Arguments.Count < MinConcatArguments)
        {
            return false;
        }

        return invocation.Expression switch
        {
            MemberAccessExpressionSyntax member => IsStringTypeName(member.Expression),
            _ => false,
        };
    }

    private static bool IsStringTypeName(ExpressionSyntax expression)
    {
        expression = Unwrap(expression);
        return expression switch
        {
            IdentifierNameSyntax id => id.Identifier.Text is StringKeyword or StringTypeName,
            PredefinedTypeSyntax pre => pre.Keyword.IsKind(SyntaxKind.StringKeyword),
            MemberAccessExpressionSyntax member => member.Name.Identifier.Text is StringTypeName,
            QualifiedNameSyntax q => q.Right.Identifier.Text is StringTypeName,
            _ => false,
        };
    }

    private static string GetInvokedName(InvocationExpressionSyntax invocation)
    {
        return invocation.Expression switch
        {
            MemberAccessExpressionSyntax member => member.Name.Identifier.Text,
            IdentifierNameSyntax id => id.Identifier.Text,
            _ => string.Empty,
        };
    }

    private static bool IsIgnoredContext(SyntaxNode node)
    {
        for (var current = node.Parent; current is not null; current = current.Parent)
        {
            if (current is AttributeSyntax)
            {
                return true;
            }

            if (current is LocalDeclarationStatementSyntax local)
            {
                return local.Modifiers.Any(SyntaxKind.ConstKeyword);
            }

            if (current is FieldDeclarationSyntax fieldDeclaration)
            {
                return fieldDeclaration.Modifiers.Any(SyntaxKind.ConstKeyword);
            }
        }

        return false;
    }

    private static string? TryInterpolation(BinaryExpressionSyntax binary)
    {
        var segments = new List<string>();
        foreach (var part in Parts(binary))
        {
            var expr = Unwrap(part);
            if (expr is InterpolatedStringExpressionSyntax)
            {
                return null;
            }

            segments.Add(expr is LiteralExpressionSyntax literal && literal.IsKind(SyntaxKind.StringLiteralExpression)
                ? string.Concat(literal.Token.ValueText.Select(EscapeChar))
                : $"{{{expr.WithoutTrivia().ToFullString()}}}");
        }

        return $"${QuoteChar}{string.Concat(segments)}{QuoteChar}";
    }

    private static string EscapeChar(char ch) =>
        ch switch
        {
            '\\' => Escaped('\\'),
            '"' => Escaped('"'),
            '\n' => Escaped('n'),
            '\r' => Escaped('r'),
            '\t' => Escaped('t'),
            _ => ch.ToString(),
        };

    private static string Escaped(char letter) => new string(new[] { '\\', letter });

    private static void Flatten(ExpressionSyntax expression, List<ExpressionSyntax> parts)
    {
        expression = Unwrap(expression);
        if (expression is BinaryExpressionSyntax binary
            && binary.IsKind(SyntaxKind.AddExpression)
            && IsStringConcat(binary))
        {
            Flatten(binary.Left, parts);
            Flatten(binary.Right, parts);
            return;
        }

        parts.Add(expression);
    }

    private static ExpressionSyntax Unwrap(ExpressionSyntax expression)
    {
        while (expression is ParenthesizedExpressionSyntax paren)
        {
            expression = paren.Expression;
        }

        return expression;
    }
}
