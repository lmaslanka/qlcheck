// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// prefer-range (plan 24b, CA1846): `s.Substring(...)` passed directly as an argument of a method call, where binding
// the call again with `s.AsSpan(...)` in its place (speculative binding) picks an overload whose parameter there is a
// `ReadOnlySpan<char>`. Methods only, not constructors; every target has that overload and the `AsSpan` overload (D4;
// plan 40 asks the index of framework APIs for both). Generated files are skipped. Finding on the `Substring` call; replacement `s.AsSpan(<same arguments>)`.
internal static class PreferRangePattern
{
    private const string SubstringMethod = "Substring";

    private const string AsSpanMethod = "AsSpan";

    private const string SpanType = "System.ReadOnlySpan`1";

    // The extension called by its qualified name, so the speculation binds whatever the file imports.
    private const string QualifiedAsSpan = "global::System.MemoryExtensions.AsSpan";

    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        foreach (var node in ctx.Nodes(SyntaxKind.InvocationExpression))
        {
            if (node is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: SubstringMethod } member } substring
                && substring.Parent is ArgumentSyntax { NameColon: null, Parent.Parent: InvocationExpressionSyntax call } argument
                && ctx.Model.GetSymbolInfo(substring).Symbol is IMethodSymbol { ContainingType.SpecialType: SpecialType.System_String }
                && ctx.Model.GetSymbolInfo(call).Symbol is IMethodSymbol)
            {
                if (SpanCall(ctx.Model, call, argument, Qualified(member.Expression, substring.ArgumentList)) is var (method, asSpan)
                    && TargetFrameworks.Allow(ctx, method)
                    && TargetFrameworks.Allow(ctx, asSpan))
                {
                    var span = substring.WithExpression(member.WithName(SyntaxFactory.IdentifierName(AsSpanMethod)));
                    ctx.ReportWith(id, substring, span.ToString());
                }
            }
        }
    }

    // `global::System.MemoryExtensions.AsSpan(s, <same arguments>)`.
    private static InvocationExpressionSyntax Qualified(ExpressionSyntax receiver, ArgumentListSyntax arguments) =>
        SyntaxFactory.InvocationExpression(
            SyntaxFactory.ParseExpression(QualifiedAsSpan),
            arguments.WithArguments(arguments.Arguments.Insert(0, SyntaxFactory.Argument(receiver.WithoutTrivia()))));

    // The call, bound again with the span in the argument's place, passes it to a `ReadOnlySpan<char>` parameter: that
    // overload and the `AsSpan` overload; null otherwise.
    private static (IMethodSymbol Method, IMethodSymbol AsSpan)? SpanCall(SemanticModel model, InvocationExpressionSyntax call, ArgumentSyntax argument, InvocationExpressionSyntax span)
    {
        var index = call.ArgumentList.Arguments.IndexOf(argument);
        var speculative = call.ReplaceNode(argument.Expression, span);
        return model.GetSpeculativeSymbolInfo(call.SpanStart, speculative, SpeculativeBindingOption.BindAsExpression).Symbol is IMethodSymbol method
            && index < method.Parameters.Length
            && method.Parameters[index].Type is INamedTypeSymbol { TypeArguments: [{ SpecialType: SpecialType.System_Char }] } parameter
            && Symbols.QualifiedName(parameter.OriginalDefinition) == SpanType
            && model.GetSpeculativeSymbolInfo(call.SpanStart, span, SpeculativeBindingOption.BindAsExpression).Symbol is IMethodSymbol asSpan
                ? (method, asSpan)
                : null;
    }
}
