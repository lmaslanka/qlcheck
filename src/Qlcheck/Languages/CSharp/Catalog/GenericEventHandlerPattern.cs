// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// generic-event-handler (plan 27, #47-49 merged, D1, D2): an event visible outside the assembly whose type is not
// `EventHandler` or `EventHandler<T>`. Overrides and interface implementations are skipped (their type is fixed
// elsewhere), and so is a delegate from a referenced assembly with the standard `void (object, TArgs : EventArgs)`
// shape (D2). Generated files are skipped. Finding on the declaration's type syntax, once per declaration; the detail
// names the replacement type. No replacement text: raise sites change too.
internal static class GenericEventHandlerPattern
{
    private const string EventArgsType = "System.EventArgs";

    private const string ManyParameters = "Use `EventHandler<T>` with an `EventArgs` class that holds the parameters.";

    private static readonly HashSet<string> EventHandlers = new(StringComparer.Ordinal) { "System.EventHandler", "System.EventHandler`1" };

    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        foreach (var (type, declared) in Events(ctx))
        {
            if (declared is { Type: INamedTypeSymbol { DelegateInvokeMethod: { } invoke } delegateType, IsOverride: false, ExplicitInterfaceImplementations.IsEmpty: true }
                && Symbols.IsVisibleOutsideAssembly(declared)
                && !IsAccepted(delegateType, invoke)
                && !Symbols.ImplementsInterface(declared))
            {
                ctx.Report(id, type, Suggestion(invoke));
            }
        }
    }

    private static IEnumerable<(TypeSyntax Type, IEventSymbol? Event)> Events(WalkContext ctx)
    {
        foreach (var field in ctx.Nodes(SyntaxKind.EventFieldDeclaration).OfType<EventFieldDeclarationSyntax>())
        {
            yield return (field.Declaration.Type, field.Declaration.Variables.Select(variable => ctx.Model.GetDeclaredSymbol(variable)).OfType<IEventSymbol>().FirstOrDefault());
        }

        foreach (var declaration in ctx.Nodes(SyntaxKind.EventDeclaration).OfType<EventDeclarationSyntax>())
        {
            yield return (declaration.Type, ctx.Model.GetDeclaredSymbol(declaration));
        }
    }

    // `EventHandler`, `EventHandler<T>`, or a referenced assembly's `void (object, TArgs : EventArgs)` delegate.
    private static bool IsAccepted(INamedTypeSymbol type, IMethodSymbol invoke) =>
        EventHandlers.Contains(Symbols.QualifiedName(type))
        || type.DeclaringSyntaxReferences.IsEmpty && invoke.ReturnsVoid && SenderArgs(invoke) is { } args && Symbols.Is(args, EventArgsType);

    // The second parameter's type of an `(object sender, T e)` signature.
    private static ITypeSymbol? SenderArgs(IMethodSymbol invoke) =>
        invoke.Parameters is [{ Type.SpecialType: SpecialType.System_Object }, var args] ? args.Type : null;

    private static string Suggestion(IMethodSymbol invoke) =>
        invoke.Parameters switch
        {
            [] => "Use `EventHandler`.",
            [var only] => $"Use `EventHandler<{Shown(only.Type)}>`.",
            _ => SenderArgs(invoke) is { } args ? $"Use `EventHandler<{Shown(args)}>`." : ManyParameters,
        };

    private static string Shown(ITypeSymbol type) => type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
}
