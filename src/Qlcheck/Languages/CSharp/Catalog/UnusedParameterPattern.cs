// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// A parameter of a method, constructor or local function that its body never reads or writes (plan 12). Like Sonar's
// S1172 and IDE0060, signatures something else dictates are skipped: methods other assemblies can call, virtual,
// abstract, override and interface members, event handlers, methods with attributes or passed as delegates, entry
// points, bodies that are empty or only throw, an extension's `this`, and `_` discards.
internal static class UnusedParameterPattern
{
    private const string EventArgsName = "System.EventArgs";

    private const string MainName = "Main";

    public static void Apply(WalkContext ctx, string id)
    {
        foreach (var node in ctx.Tree.GetRoot().DescendantNodes())
        {
            if (Signature(node) is not { } signature || DoesNothing(signature.Body))
            {
                continue;
            }

            var unused = Unused(ctx, node, signature.Parameters);
            if (unused.Count > 0 && ctx.Model.GetDeclaredSymbol(node) is IMethodSymbol method && !SignatureIsDictated(ctx, method))
            {
                foreach (var parameter in unused)
                {
                    ctx.Report(id, parameter, $"Remove `{parameter.Identifier.Text}` or use it.");
                }
            }
        }
    }

    // A method, constructor, operator or local function with a body and no attributes.
    private static (ParameterListSyntax Parameters, SyntaxNode Body)? Signature(SyntaxNode node) =>
        node switch
        {
            BaseMethodDeclarationSyntax { AttributeLists.Count: 0 } declared when ((SyntaxNode?)declared.Body ?? declared.ExpressionBody) is { } body =>
                (declared.ParameterList, body),
            LocalFunctionStatementSyntax { AttributeLists.Count: 0 } local when ((SyntaxNode?)local.Body ?? local.ExpressionBody) is { } body =>
                (local.ParameterList, body),
            _ => null,
        };

    // Searched in the whole declaration, so a constructor's `: base(x)` counts as a use.
    private static List<ParameterSyntax> Unused(WalkContext ctx, SyntaxNode declaration, ParameterListSyntax parameters) =>
        parameters.Parameters
            .Where(parameter => IsCandidate(parameter) && ctx.Model.GetDeclaredSymbol(parameter) is { } symbol && !IsUsed(ctx, declaration, symbol))
            .ToList();

    private static bool IsCandidate(ParameterSyntax parameter) =>
        parameter.AttributeLists.Count == 0
        && !parameter.Modifiers.Any(SyntaxKind.ThisKeyword)
        && !parameter.Identifier.Text.StartsWith('_');

    private static bool SignatureIsDictated(WalkContext ctx, IMethodSymbol method) =>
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

    private static bool DoesNothing(SyntaxNode body) =>
        body switch
        {
            BlockSyntax { Statements: [] } => true,
            BlockSyntax { Statements: [ThrowStatementSyntax] } => true,
            ArrowExpressionClauseSyntax { Expression: ThrowExpressionSyntax } => true,
            _ => false,
        };

    private static bool IsUsed(WalkContext ctx, SyntaxNode declaration, IParameterSymbol parameter) =>
        declaration.DescendantNodes()
            .OfType<IdentifierNameSyntax>()
            .Where(name => name.Identifier.Text == parameter.Name)
            .Any(name => SymbolEqualityComparer.Default.Equals(ctx.Model.GetSymbolInfo(name).Symbol, parameter));
}
