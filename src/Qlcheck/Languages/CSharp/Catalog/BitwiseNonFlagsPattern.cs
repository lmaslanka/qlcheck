// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// no-bitwise-non-flags (plan 23): `&`, `|`, `^` (and their compound assignments) on an enum without `[Flags]`, or
// `HasFlag` on one (D6), for enums declared in this compilation's source only (D3). An operation after a cast to an
// integer is not an enum operation. One Finding per chain, on the outermost operation; the detail names the enum.
// Generated files are skipped.
internal static class BitwiseNonFlagsPattern
{
    private const string HasFlagMethod = "HasFlag";

    private static readonly SyntaxKind[] OperatorKinds =
    [
        SyntaxKind.BitwiseAndExpression, SyntaxKind.BitwiseOrExpression, SyntaxKind.ExclusiveOrExpression,
        SyntaxKind.AndAssignmentExpression, SyntaxKind.OrAssignmentExpression, SyntaxKind.ExclusiveOrAssignmentExpression,
    ];

    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        foreach (var node in OperatorKinds.SelectMany(ctx.Nodes))
        {
            if (!InsideChain(node) && SourceEnumWithoutFlags(ctx.Model.GetOperation(node)?.Type) is { } type)
            {
                ctx.Report(id, node, Detail(type));
            }
        }

        foreach (var node in ctx.Nodes(SyntaxKind.InvocationExpression))
        {
            if (ctx.Model.GetOperation(node) is IInvocationOperation { TargetMethod.Name: HasFlagMethod, Instance: { } instance }
                && SourceEnumWithoutFlags(Unconverted(instance).Type) is { } type)
            {
                ctx.Report(id, node, Detail(type));
            }
        }
    }

    // An operand of an enclosing `&`, `|` or `^`: the chain is reported once, at its top.
    private static bool InsideChain(SyntaxNode node)
    {
        var parent = node.Parent;
        while (parent is ParenthesizedExpressionSyntax)
        {
            parent = parent.Parent;
        }

        return parent is not null && Array.IndexOf(OperatorKinds, parent.Kind()) >= 0;
    }

    // The enum (unwrapping `Nullable<T>`) when it has no `[Flags]` and is declared in source.
    private static INamedTypeSymbol? SourceEnumWithoutFlags(ITypeSymbol? type) =>
        type is not null
        && Symbols.WithoutNullable(type) is INamedTypeSymbol { TypeKind: TypeKind.Enum } named
        && !FlagsEnums.IsFlags(named)
        && named.Locations.Any(location => location.IsInSource)
            ? named
            : null;

    private static IOperation Unconverted(IOperation operation) =>
        operation is IConversionOperation conversion ? Unconverted(conversion.Operand) : operation;

    private static string Detail(INamedTypeSymbol type) => $"`{type.Name}` has no `[Flags]`.";
}
