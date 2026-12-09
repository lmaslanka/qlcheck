// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// no-xxe (plan 30, .NET Core semantics, D14): `DtdProcessing.Parse` assigned to the `DtdProcessing` property of
// `XmlReaderSettings` or `XmlTextReader`, and an `XmlResolver` property of `XmlReaderSettings`, `XmlDocument` or
// `XmlTextReader` set to a new `XmlUrlResolver` (or subclass) or to `XmlResolver.FileSystemResolver`. `null`,
// `ThrowingResolver`, `XmlSecureResolver`, other resolvers and unknown values are not reported. Test files and generated
// code are skipped (D1). Finding on the assignment (statement or initializer member). The advice names
// `XmlResolver.ThrowingResolver` only where every target has it (.NET 7, plan 40).
internal static class XxePattern
{
    private const string BeforeThrowingResolverMessage = "Do not let this XML parser process DTDs or resolve external resources: a crafted document can then read local files, call internal URLs, or expand entities until memory runs out (XXE). Keep `DtdProcessing.Prohibit` (the default), and leave `XmlResolver` unset or set it to `null`.";

    private const string ThrowingResolverApi = "P:System.Xml.XmlResolver.ThrowingResolver";

    private const string DtdProperty = "DtdProcessing";

    private const string ResolverProperty = "XmlResolver";

    private const string DtdProcessingType = "System.Xml.DtdProcessing";

    private const string UrlResolverType = "System.Xml.XmlUrlResolver";

    private const string ResolverType = "System.Xml.XmlResolver";

    private const string FileSystemResolver = "FileSystemResolver";

    // `DtdProcessing.Parse`.
    private const int Parse = 2;

    private static readonly HashSet<string> DtdOwners = new(StringComparer.Ordinal) { "System.Xml.XmlReaderSettings", "System.Xml.XmlTextReader" };

    private static readonly HashSet<string> ResolverOwners = new(StringComparer.Ordinal) { "System.Xml.XmlReaderSettings", "System.Xml.XmlDocument", "System.Xml.XmlTextReader" };

    public static void Apply(WalkContext ctx, string id)
    {
        if (SecurityFiles.IsSkipped(ctx))
        {
            return;
        }

        var message = TargetFrameworks.Allow(ctx, ThrowingResolverApi) ? ctx.Message(id) : BeforeThrowingResolverMessage;
        foreach (var assignment in ctx.Nodes(SyntaxKind.SimpleAssignmentExpression).OfType<AssignmentExpressionSyntax>())
        {
            if (ctx.Model.GetSymbolInfo(assignment.Left).Symbol is IPropertySymbol { ContainingType: var owner } property
                && IsUnsafe(ctx.Model, property.Name, Symbols.QualifiedName(owner), assignment.Right))
            {
                ctx.ReportCustom(id, assignment, message);
            }
        }
    }

    private static bool IsUnsafe(SemanticModel model, string property, string owner, ExpressionSyntax value) =>
        property switch
        {
            DtdProperty => DtdOwners.Contains(owner) && IsParse(model, value),
            ResolverProperty => ResolverOwners.Contains(owner) && IsResolving(model, value),
            _ => false,
        };

    private static bool IsParse(SemanticModel model, ExpressionSyntax value) =>
        model.GetTypeInfo(value).Type is { } type && Symbols.QualifiedName(type) == DtdProcessingType && model.GetConstantValue(value).Value is Parse;

    private static bool IsResolving(SemanticModel model, ExpressionSyntax value) =>
        value switch
        {
            BaseObjectCreationExpressionSyntax creation => Symbols.Is(model.GetTypeInfo(creation).Type, UrlResolverType),
            MemberAccessExpressionSyntax access => model.GetSymbolInfo(access).Symbol is IPropertySymbol { Name: FileSystemResolver, ContainingType: var type } && Symbols.QualifiedName(type) == ResolverType,
            _ => false,
        };
}
