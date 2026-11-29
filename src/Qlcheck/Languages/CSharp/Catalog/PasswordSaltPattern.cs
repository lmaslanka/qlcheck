// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// The `salt` argument of a password key derivation (Rfc2898DeriveBytes, its static Pbkdf2, or ASP.NET Core's
// KeyDerivation.Pbkdf2) holds the same bytes on every run (plan 15). The argument is found by parameter name, so
// named and reordered arguments work. It is looked through one local, or one static readonly field with an
// initializer, that nothing else in the file writes or passes on: `var salt = new byte[16]; Fill(salt);` is random.
internal static class PasswordSaltPattern
{
    private const string SaltParameter = "salt";

    private const string Pbkdf2Method = "Pbkdf2";

    private const string Rfc2898Type = "System.Security.Cryptography.Rfc2898DeriveBytes";

    private const string KeyDerivationType = "Microsoft.AspNetCore.Cryptography.KeyDerivation.KeyDerivation";

    public static void Apply(WalkContext ctx, string id)
    {
        var salts = ctx.Nodes(SyntaxKind.InvocationExpression)
            .Concat(ctx.Nodes(SyntaxKind.ObjectCreationExpression))
            .Concat(ctx.Nodes(SyntaxKind.ImplicitObjectCreationExpression))
            .Select(node => SaltArgument(ctx, node))
            .OfType<ArgumentSyntax>()
            .ToHashSet();
        foreach (var salt in salts)
        {
            if (IsFixed(ctx, salt, salts))
            {
                ctx.Report(id, salt.Expression);
            }
        }
    }

    private static ArgumentSyntax? SaltArgument(WalkContext ctx, SyntaxNode node)
    {
        var (method, arguments) = ctx.Model.GetOperation(node) switch
        {
            IInvocationOperation call => (call.TargetMethod, call.Arguments),
            IObjectCreationOperation { Constructor: { } constructor } creation => (constructor, creation.Arguments),
            _ => (null, []),
        };
        if (method is null || !IsKeyDerivation(method))
        {
            return null;
        }

        return arguments.Where(argument => argument.Parameter?.Name == SaltParameter)
            .Select(argument => argument.Syntax)
            .OfType<ArgumentSyntax>()
            .FirstOrDefault();
    }

    private static bool IsKeyDerivation(IMethodSymbol method) =>
        (Symbols.QualifiedName(method.ContainingType), method.MethodKind, method.Name) switch
        {
            (Rfc2898Type, MethodKind.Constructor, _) => true,
            (Rfc2898Type or KeyDerivationType, _, Pbkdf2Method) => true,
            _ => false,
        };

    private static bool IsFixed(WalkContext ctx, ArgumentSyntax salt, HashSet<ArgumentSyntax> salts)
    {
        if (FixedBytes.Is(ctx.Model, salt.Expression))
        {
            return true;
        }

        var symbol = Symbols.SymbolOf(ctx, salt.Expression);
        if (symbol is not (ILocalSymbol or IFieldSymbol { IsStatic: true, IsReadOnly: true })
            || symbol.DeclaringSyntaxReferences is not [var reference]
            || reference.GetSyntax() is not VariableDeclaratorSyntax { Initializer.Value: var value }
            || IsWrittenOrPassedOn(ctx, symbol, salts))
        {
            return false;
        }

        var model = ctx.Model.Compilation.GetSemanticModel(value.SyntaxTree);
        return FixedBytes.Is(model, value);
    }

    // A reference in this file, other than a salt argument, that assigns the variable or one of its elements, or
    // passes it to a call that may fill it.
    private static bool IsWrittenOrPassedOn(WalkContext ctx, ISymbol symbol, HashSet<ArgumentSyntax> salts) =>
        ctx.Tree.GetRoot().DescendantNodes()
            .OfType<IdentifierNameSyntax>()
            .Where(name => name.Identifier.ValueText == symbol.Name
                && SymbolEqualityComparer.Default.Equals(Symbols.SymbolOf(ctx, name), symbol))
            .Select(Outermost)
            .Any(reference => reference.Parent switch
            {
                ArgumentSyntax argument => !salts.Contains(argument),
                AssignmentExpressionSyntax assignment => assignment.Left == reference,
                ElementAccessExpressionSyntax access => access.Parent is AssignmentExpressionSyntax assignment && assignment.Left == access,
                _ => false,
            });

    // `C.Salt` for the `Salt` in it, so its parent is the argument or assignment.
    private static ExpressionSyntax Outermost(IdentifierNameSyntax name) =>
        name.Parent is MemberAccessExpressionSyntax member && member.Name == name ? member : name;
}
