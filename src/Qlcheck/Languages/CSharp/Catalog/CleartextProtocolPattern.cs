// Copyright (c) qlcheck contributors.
using System.Net;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// no-cleartext-protocol (plan 30, D3-D6): a string literal that parses as an absolute `http`, `ftp`, `telnet` or `ws`
// URI with a host that is not local (`localhost`, loopback, `*.localhost`, `*.local`), an example domain, or a wildcard
// listen address; and a constant `false` assigned to `SmtpClient.EnableSsl`. XML namespace identifiers are skipped
// (D4): well-known namespace hosts, literals converted to `XNamespace` or passed to `XNamespace.Get`, namespace
// parameters of `System.Xml` methods, and constants named `...Namespace`, `...Ns` or `...Xmlns`. Attribute arguments,
// interpolated strings, test files and generated code are skipped. Finding on the literal or the assignment.
internal static class CleartextProtocolPattern
{
    private const string SmtpClientType = "System.Net.Mail.SmtpClient";

    private const string EnableSslProperty = "EnableSsl";

    private const string XNamespaceType = "System.Xml.Linq.XNamespace";

    private const string XmlNamespacePrefix = "System.Xml";

    private const string NamespaceManagerType = "System.Xml.XmlNamespaceManager";

    private const string UriParameter = "uri";

    private const string SchemasPrefix = "schemas.";

    private static readonly HashSet<string> CleartextSchemes = new(StringComparer.OrdinalIgnoreCase) { "http", "ftp", "telnet", "ws" };

    private static readonly HashSet<string> LocalHosts = new(StringComparer.OrdinalIgnoreCase) { "localhost", "0.0.0.0", "[::]" };

    private static readonly string[] LocalSuffixes = [".localhost", ".local", ".example"];

    private static readonly string[] ExampleDomains = ["example.com", "example.org", "example.net"];

    private static readonly HashSet<string> NamespaceHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "www.w3.org", "json-schema.org", "purl.org", "docs.oasis-open.org", "xmlns.com", "ns.adobe.com",
    };

    private static readonly HashSet<string> NamespaceParameters = new(StringComparer.Ordinal) { "ns", "namespaceURI", "namespaceUri", "namespaceName" };

    private static readonly string[] NamespaceConstantSuffixes = ["Namespace", "Ns", "Xmlns"];

    public static void Apply(WalkContext ctx, string id)
    {
        if (SecurityFiles.IsSkipped(ctx))
        {
            return;
        }

        foreach (var literal in ctx.Nodes(SyntaxKind.StringLiteralExpression).OfType<LiteralExpressionSyntax>())
        {
            if (CleartextHost(literal.Token.ValueText) is { } host && !IsNamespaceHost(host) && !IsNamespaceContext(ctx.Model, literal))
            {
                ctx.Report(id, literal);
            }
        }

        foreach (var assignment in ctx.Nodes(SyntaxKind.SimpleAssignmentExpression).OfType<AssignmentExpressionSyntax>())
        {
            if (ctx.Model.GetConstantValue(assignment.Right).Value is false
                && ctx.Model.GetSymbolInfo(assignment.Left).Symbol is IPropertySymbol { Name: EnableSslProperty, ContainingType: var owner }
                && Symbols.Is(owner, SmtpClientType))
            {
                ctx.Report(id, assignment);
            }
        }
    }

    // The host of a clear-text URI that is a real destination; null otherwise.
    private static string? CleartextHost(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Host.Length > 0 && CleartextSchemes.Contains(uri.Scheme) && !IsLocal(uri.Host)
            ? uri.Host
            : null;

    private static bool IsLocal(string host) =>
        LocalHosts.Contains(host)
        || Array.Exists(LocalSuffixes, suffix => host.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
        || Array.Exists(ExampleDomains, domain => host.Equals(domain, StringComparison.OrdinalIgnoreCase) || host.EndsWith($".{domain}", StringComparison.OrdinalIgnoreCase))
        || (IPAddress.TryParse(host, out var address) && IPAddress.IsLoopback(address));

    private static bool IsNamespaceHost(string host) =>
        NamespaceHosts.Contains(host) || host.StartsWith(SchemasPrefix, StringComparison.OrdinalIgnoreCase);

    private static bool IsNamespaceContext(SemanticModel model, LiteralExpressionSyntax literal)
    {
        if (literal.Ancestors().Any(ancestor => ancestor is AttributeSyntax) || IsNamespaceConstant(literal))
        {
            return true;
        }

        if (model.GetTypeInfo(literal).ConvertedType is { } converted && Symbols.QualifiedName(converted) == XNamespaceType)
        {
            return true;
        }

        return literal.Parent is ArgumentSyntax argument && IsNamespaceParameter(model.GetOperation(argument) as IArgumentOperation);
    }

    private static bool IsNamespaceConstant(LiteralExpressionSyntax literal) =>
        literal.Parent is EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax { Identifier.ValueText: var name, Parent.Parent: var declaration } }
        && declaration switch
        {
            FieldDeclarationSyntax field => field.Modifiers.Any(SyntaxKind.ConstKeyword),
            LocalDeclarationStatementSyntax local => local.IsConst,
            _ => false,
        }
        && Array.Exists(NamespaceConstantSuffixes, suffix => name.EndsWith(suffix, StringComparison.Ordinal));

    // `XNamespace.Get(...)`, a namespace parameter of a `System.Xml` method, or `XmlNamespaceManager`'s `uri`.
    private static bool IsNamespaceParameter(IArgumentOperation? argument)
    {
        if (argument?.Parameter is not { ContainingSymbol: IMethodSymbol { ContainingType: var owner } } parameter)
        {
            return false;
        }

        var ownerName = Symbols.QualifiedName(owner);
        return ownerName == XNamespaceType
            || (ownerName.StartsWith(XmlNamespacePrefix, StringComparison.Ordinal) && NamespaceParameters.Contains(parameter.Name))
            || (ownerName == NamespaceManagerType && parameter.Name == UriParameter);
    }
}
