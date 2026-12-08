// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// safe-cast (plan 24b, D11): a cast or `as` that can never succeed, judged on the operand's source type: the type
// under a wrapping `(object)` or `as object`, or a type parameter by its constraints; plus `Enumerable.Cast<T>()` and
// `OfType<T>()` whose element type can never be `T`. `RuntimeConversions.CanBe` decides. Generated files are
// skipped. Finding on the conversion; the detail says what happens.
internal static class SafeCastPattern
{
    private const string Throws = "It always throws.";

    private const string AlwaysNull = "It is always null.";

    private const string AlwaysEmpty = "It is always empty.";

    private const string EnumerableType = "System.Linq.Enumerable";

    private const string CastMethod = "Cast";

    private const string OfTypeMethod = "OfType";

    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        foreach (var node in ctx.Nodes(SyntaxKind.CastExpression))
        {
            var cast = (CastExpressionSyntax)node;
            Judge(ctx, id, cast, Source(ctx.Model, cast.Expression), ctx.Model.GetTypeInfo(cast.Type).Type, Throws);
        }

        foreach (var node in ctx.Nodes(SyntaxKind.AsExpression))
        {
            var conversion = (BinaryExpressionSyntax)node;
            Judge(ctx, id, conversion, Source(ctx.Model, conversion.Left), ctx.Model.GetTypeInfo(conversion.Right).Type, AlwaysNull);
        }

        foreach (var node in ctx.Nodes(SyntaxKind.InvocationExpression))
        {
            if (ctx.Model.GetOperation(node) is IInvocationOperation { TargetMethod: { Name: CastMethod or OfTypeMethod, TypeArguments: [var target] } method, Arguments: [var source, ..] }
                && Symbols.QualifiedName(method.ContainingType) == EnumerableType)
            {
                Judge(ctx, id, node, ElementType(source.Value), target, method.Name == CastMethod ? Throws : AlwaysEmpty);
            }
        }
    }

    private static void Judge(WalkContext ctx, string id, SyntaxNode node, ITypeSymbol? source, ITypeSymbol? target, string detail)
    {
        if (source is not null
            && target is not null
            && ctx.Model.Compilation is CSharpCompilation compilation
            && RuntimeConversions.CanBe(compilation, source, target) == false)
        {
            ctx.Report(id, node, detail);
        }
    }

    // The type under `(object)x` or `x as object`, or the operand's own type when it is a type parameter.
    private static ITypeSymbol? Source(SemanticModel model, ExpressionSyntax operand)
    {
        var inner = Shapes.Unwrapped(operand) switch
        {
            CastExpressionSyntax cast when IsObject(model, cast.Type) => cast.Expression,
            BinaryExpressionSyntax { RawKind: (int)SyntaxKind.AsExpression } conversion when IsObject(model, conversion.Right) => conversion.Left,
            _ => null,
        };
        if (inner is not null)
        {
            return model.GetTypeInfo(inner).Type;
        }

        return model.GetTypeInfo(operand).Type as ITypeParameterSymbol;
    }

    private static bool IsObject(SemanticModel model, ExpressionSyntax type) =>
        model.GetTypeInfo(type).Type?.SpecialType == SpecialType.System_Object;

    // The element type of the sequence a `Cast`/`OfType` call reads, when it is one `IEnumerable<T>`.
    private static ITypeSymbol? ElementType(IOperation source)
    {
        var type = (source is IConversionOperation conversion ? conversion.Operand : source).Type;
        if (type is IArrayTypeSymbol array)
        {
            return array.ElementType;
        }

        var sequences = type is null ? [] : type.AllInterfaces.Prepend(type as INamedTypeSymbol)
            .OfType<INamedTypeSymbol>()
            .Where(candidate => candidate.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IEnumerable_T)
            .ToList();
        return sequences is [var sequence] ? sequence.TypeArguments[0] : null;
    }
}
