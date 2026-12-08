// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// Signatures something other than the method's own body fixes, and bodies that do nothing (moved from
// UnusedParameterPattern for plan 28's unused-type-parameter).
internal static class Signatures
{
    private const string EventArgsName = "System.EventArgs";

    private const string MainName = "Main";

    // Something other than the body fixes the signature: polymorphism or a partial part, an entry point or a member
    // other assemblies can call, an interface, an event handler shape, or a use as a method group.
    public static bool IsDictated(WalkContext ctx, IMethodSymbol method) =>
        IsPolymorphicOrPartial(method)
        || IsEntryPointOrApi(method)
        || Symbols.ImplementsInterface(method)
        || IsEventHandler(method)
        || IsPassedAsDelegate(ctx, method);

    private static bool IsPolymorphicOrPartial(IMethodSymbol method) =>
        method is { IsVirtual: true } or { IsAbstract: true } or { IsOverride: true } or { IsExtern: true } or { IsPartialDefinition: true }
        || method.PartialImplementationPart is not null
        || method.PartialDefinitionPart is not null;

    private static bool IsEntryPointOrApi(IMethodSymbol method) =>
        method.Name == MainName || (method.MethodKind != MethodKind.LocalFunction && Symbols.IsVisibleOutsideAssembly(method));

    private static bool IsEventHandler(IMethodSymbol method) =>
        method.Parameters is [{ Type.SpecialType: SpecialType.System_Object }, var args] && Symbols.Is(args.Type, EventArgsName);

    // The method's name used anywhere other than as the target of a call: a method group, so the delegate type
    // dictates the parameters.
    private static bool IsPassedAsDelegate(WalkContext ctx, IMethodSymbol method) =>
        ctx.Tree.GetRoot().DescendantNodes()
            .OfType<SimpleNameSyntax>()
            .Where(name => name.Identifier.Text == method.Name && !IsCallTarget(name))
            .Any(name => Resolved(ctx.Model.GetSymbolInfo(name))
                .Any(symbol => SymbolEqualityComparer.Default.Equals(symbol.OriginalDefinition, method.OriginalDefinition)));

    // A method group converted to a delegate binds to one symbol; an unconverted one lists its candidates.
    private static IEnumerable<ISymbol> Resolved(SymbolInfo info) =>
        info.Symbol is { } symbol ? [symbol] : info.CandidateSymbols;

    private static bool IsCallTarget(SimpleNameSyntax name) =>
        (name.Parent is InvocationExpressionSyntax invocation && invocation.Expression == name)
        || (name.Parent is MemberAccessExpressionSyntax member && member.Name == name && member.Parent is InvocationExpressionSyntax call && call.Expression == member)
        || name.Parent is NameColonSyntax;

    // An empty body, or one that only throws.
    public static bool DoesNothing(SyntaxNode body) =>
        body switch
        {
            BlockSyntax { Statements: [] } => true,
            BlockSyntax { Statements: [ThrowStatementSyntax] } => true,
            ArrowExpressionClauseSyntax { Expression: ThrowExpressionSyntax } => true,
            _ => false,
        };
}
