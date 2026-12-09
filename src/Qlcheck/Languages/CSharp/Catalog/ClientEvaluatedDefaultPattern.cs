// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// client-evaluated-default (plan 29, D3, D4): the value of an EF Core `HasDefaultValue` call (a method declared under
// `Microsoft.EntityFrameworkCore`, or by name when the call does not bind) that is or contains an invocation, or reads
// `Now`/`UtcNow`/`Today` of `DateTime`/`DateTimeOffset`, outside any `new` expression or lambda. Constants, enum
// members, `new` expressions and static fields and properties are fixed values and are not reported. Generated files
// (EF's model snapshot and `.Designer.cs`) are skipped. Finding on the argument.
internal static class ClientEvaluatedDefaultPattern
{
    private const string MethodName = "HasDefaultValue";

    private const string EfNamespace = "Microsoft.EntityFrameworkCore";

    private static readonly HashSet<string> ClockProperties = new(StringComparer.Ordinal) { "Now", "UtcNow", "Today" };

    private static readonly HashSet<string> ClockTypes = new(StringComparer.Ordinal) { "DateTime", "DateTimeOffset" };

    private static readonly HashSet<string> QualifiedClockTypes = new(StringComparer.Ordinal) { "System.DateTime", "System.DateTimeOffset" };

    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        foreach (var invocation in ctx.Nodes(SyntaxKind.InvocationExpression).OfType<InvocationExpressionSyntax>())
        {
            if (invocation is { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: MethodName }, ArgumentList.Arguments: [var argument, ..] }
                && IsEfCall(ctx.Model, invocation)
                && !ctx.Model.GetConstantValue(argument.Expression).HasValue
                && IsComputed(ctx.Model, argument.Expression))
            {
                ctx.Report(id, argument.Expression);
            }
        }
    }

    private static bool IsEfCall(SemanticModel model, InvocationExpressionSyntax invocation) =>
        model.GetOperation(invocation) is not IInvocationOperation { TargetMethod: var method }
        || (method.ContainingNamespace?.ToDisplayString().StartsWith(EfNamespace, StringComparison.Ordinal) ?? false);

    private static bool IsComputed(SemanticModel model, ExpressionSyntax value) =>
        value.DescendantNodesAndSelf(node => node is not (BaseObjectCreationExpressionSyntax or AnonymousFunctionExpressionSyntax))
            .Any(node => node switch
            {
                InvocationExpressionSyntax call => !IsNameof(model, call),
                MemberAccessExpressionSyntax access => IsClockRead(model, access),
                _ => false,
            });

    private static bool IsNameof(SemanticModel model, InvocationExpressionSyntax call) =>
        call.Expression is IdentifierNameSyntax { Identifier.ValueText: "nameof" } && model.GetConstantValue(call).HasValue;

    // `DateTime.Now`, `DateTimeOffset.UtcNow`... by symbol, or by the receiver's name when it does not bind.
    private static bool IsClockRead(SemanticModel model, MemberAccessExpressionSyntax access)
    {
        if (!ClockProperties.Contains(access.Name.Identifier.ValueText))
        {
            return false;
        }

        return model.GetSymbolInfo(access).Symbol is IPropertySymbol { IsStatic: true, ContainingType: var type }
            ? QualifiedClockTypes.Contains(Symbols.QualifiedName(type))
            : access.Expression is IdentifierNameSyntax { Identifier.ValueText: var receiver } && ClockTypes.Contains(receiver);
    }
}
