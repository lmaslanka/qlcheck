// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Qlcheck.Languages.CSharp.Catalog;

// no-shadow (plan 28, D13): a local (declarator, `foreach`, `catch`, pattern or `out var` designation) or a
// parameter of a lambda, anonymous method or local function, named exactly like a field or property of the containing
// type, declared there or inherited and not private. In a static context (a static member, static local function or
// static lambda) instance members are not counted. Method, constructor, primary-constructor and positional parameters
// are not candidates; nor is `_`. Generated files are skipped. Finding on the identifier; the detail names the member.
internal static class ShadowPattern
{
    private const string Discard = "_";

    private static readonly SyntaxKind[] Declarations =
    [
        SyntaxKind.VariableDeclarator, SyntaxKind.ForEachStatement, SyntaxKind.CatchDeclaration, SyntaxKind.SingleVariableDesignation, SyntaxKind.Parameter,
    ];

    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        foreach (var node in Declarations.SelectMany(ctx.Nodes))
        {
            if (Variable(ctx.Model, node) is var (identifier, variable)
                && identifier.ValueText != Discard
                && Hidden(variable) is { } member)
            {
                var kind = member is IFieldSymbol ? "field" : "property";
                ctx.Report(id, identifier, $"It hides the {kind} `{member.Name}`.");
            }
        }
    }

    // A candidate's identifier and symbol: a local, or a parameter of a lambda, anonymous method or local function.
    private static (SyntaxToken Identifier, ISymbol Symbol)? Variable(SemanticModel model, SyntaxNode node)
    {
        var identifier = node switch
        {
            VariableDeclaratorSyntax { Parent.Parent: LocalDeclarationStatementSyntax or ForStatementSyntax or UsingStatementSyntax } declarator => declarator.Identifier,
            ForEachStatementSyntax loop => loop.Identifier,
            CatchDeclarationSyntax catchDeclaration => catchDeclaration.Identifier,
            SingleVariableDesignationSyntax designation => designation.Identifier,
            ParameterSyntax { Parent.Parent: AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax } parameter => parameter.Identifier,
            ParameterSyntax { Parent: SimpleLambdaExpressionSyntax } parameter => parameter.Identifier,
            _ => default,
        };
        return identifier.IsKind(SyntaxKind.None) || model.GetDeclaredSymbol(node) is not { } symbol ? null : (identifier, symbol);
    }

    // The field or property of the type the variable's name hides.
    private static ISymbol? Hidden(ISymbol variable)
    {
        var isStatic = InStaticContext(variable.ContainingSymbol);
        for (var type = variable.ContainingType; type is not null; type = type.BaseType)
        {
            var own = SymbolEqualityComparer.Default.Equals(type, variable.ContainingType);
            var member = type.GetMembers(variable.Name)
                .FirstOrDefault(candidate => candidate is IFieldSymbol or IPropertySymbol
                    && !candidate.IsImplicitlyDeclared
                    && (own || candidate.DeclaredAccessibility != Accessibility.Private)
                    && (candidate.IsStatic || !isStatic));
            if (member is not null)
            {
                return member;
            }
        }

        return null;
    }

    private static bool InStaticContext(ISymbol? symbol)
    {
        for (var current = symbol; current is not null and not INamedTypeSymbol; current = current.ContainingSymbol)
        {
            if (current.IsStatic)
            {
                return true;
            }
        }

        return false;
    }
}
