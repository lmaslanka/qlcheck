// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// The `salt` argument of a password key derivation (Rfc2898DeriveBytes, its static Pbkdf2, or ASP.NET Core's
// KeyDerivation.Pbkdf2) holds the same bytes on every run (plan 15). The argument is found by parameter name, so
// named and reordered arguments work. It is looked through as `FixedBytes.IsFixedValue` does (plan 32 moved it there):
// `var salt = new byte[16]; Fill(salt);` is random.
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
            .Select(argument => argument.Expression)
            .ToHashSet();
        foreach (var salt in salts)
        {
            if (FixedBytes.IsFixedValue(ctx, salt, salts))
            {
                ctx.Report(id, salt);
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
}
