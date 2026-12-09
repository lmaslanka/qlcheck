// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// no-world-accessible-file (plan 30, narrowed to world-writable): `UnixFileMode.OtherWrite` where `SetValues.IsSet`,
// and a `FileSystemAccessRule` creation for Everyone (the string `"Everyone"`, `new NTAccount("Everyone")` or
// `new SecurityIdentifier(WellKnownSidType.WorldSid, ...)`, directly or through one local nothing rewrites) whose
// constant rights include a write right and whose type is `Allow`. Test files and generated code are skipped (D1).
// Finding on the `OtherWrite` access or the rule creation.
internal static class WorldAccessibleFilePattern
{
    private const string UnixFileModeType = "System.IO.UnixFileMode";

    private const string OtherWrite = "OtherWrite";

    private const string RuleType = "System.Security.AccessControl.FileSystemAccessRule";

    private const string NtAccountType = "System.Security.Principal.NTAccount";

    private const string SidType = "System.Security.Principal.SecurityIdentifier";

    private const string WellKnownSidType = "System.Security.Principal.WellKnownSidType";

    private const string WorldSid = "WorldSid";

    private const string Everyone = "Everyone";

    private const string IdentityParameter = "identity";

    private const string RightsParameter = "fileSystemRights";

    private const string TypeParameter = "type";

    // `FileSystemRights.Write`: WriteData | AppendData | WriteExtendedAttributes | WriteAttributes, which `Modify` and
    // `FullControl` include and the read rights do not.
    private const int WriteRights = 278;

    private const int Allow = 0;

    public static void Apply(WalkContext ctx, string id)
    {
        if (SecurityFiles.IsSkipped(ctx))
        {
            return;
        }

        foreach (var access in ctx.Nodes(SyntaxKind.SimpleMemberAccessExpression).OfType<MemberAccessExpressionSyntax>())
        {
            if (ctx.Model.GetSymbolInfo(access).Symbol is IFieldSymbol { Name: OtherWrite, ContainingType: var type }
                && Symbols.QualifiedName(type) == UnixFileModeType
                && SetValues.IsSet(access))
            {
                ctx.Report(id, access);
            }
        }

        foreach (var creation in ctx.Nodes(SyntaxKind.ObjectCreationExpression))
        {
            if (ctx.Model.GetOperation(creation) is IObjectCreationOperation { Constructor.ContainingType: var type } operation
                && Symbols.QualifiedName(type) == RuleType
                && GrantsWorldWrite(ctx.Model, operation))
            {
                ctx.Report(id, creation);
            }
        }
    }

    private static bool GrantsWorldWrite(SemanticModel model, IObjectCreationOperation rule) =>
        Argument(rule, RightsParameter)?.ConstantValue.Value is int rights && (rights & WriteRights) != 0
        && Argument(rule, TypeParameter)?.ConstantValue.Value is Allow
        && Argument(rule, IdentityParameter) is { } identity
        && IsEveryone(model, identity);

    private static IOperation? Argument(IObjectCreationOperation creation, string parameter) =>
        creation.Arguments.FirstOrDefault(argument => argument.Parameter?.Name == parameter)?.Value is { } value ? Unconverted(value) : null;

    private static IOperation Unconverted(IOperation operation) =>
        operation is IConversionOperation conversion ? Unconverted(conversion.Operand) : operation;

    // The string "Everyone", an `NTAccount` for it, or the world SID; a local is followed to its initializer.
    private static bool IsEveryone(SemanticModel model, IOperation identity) =>
        identity switch
        {
            { ConstantValue: { HasValue: true, Value: string name } } => name.Equals(Everyone, StringComparison.OrdinalIgnoreCase),
            IObjectCreationOperation { Constructor.ContainingType: var type } creation => IsEveryoneCreation(type, creation),
            ILocalReferenceOperation local => Initializer(model, local) is { } value && IsEveryone(model, value),
            _ => false,
        };

    private static bool IsEveryoneCreation(INamedTypeSymbol type, IObjectCreationOperation creation)
    {
        var first = creation.Arguments.FirstOrDefault()?.Value is { } value ? Unconverted(value) : null;
        return Symbols.QualifiedName(type) switch
        {
            NtAccountType => first?.ConstantValue.Value is string name && name.Equals(Everyone, StringComparison.OrdinalIgnoreCase),
            SidType => first is IFieldReferenceOperation { Field: { Name: WorldSid, ContainingType: var sidKind } } && Symbols.QualifiedName(sidKind) == WellKnownSidType,
            _ => false,
        };
    }

    // A local's initializer, when nothing writes the local between its declaration and this use.
    private static IOperation? Initializer(SemanticModel model, ILocalReferenceOperation reference)
    {
        if (reference.Local.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() is not VariableDeclaratorSyntax { Initializer.Value: var value } declarator
            || LocalFacts.WrittenBetween(model, reference.Local, declarator, reference.Syntax))
        {
            return null;
        }

        return model.GetOperation(value) is { } operation ? Unconverted(operation) : null;
    }
}
