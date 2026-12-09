// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// The crypto revivals of plan 32: sound algorithms made unsafe by how they are called. Types and members match by
// qualified name, so derived types count and user types that share a name do not. Test files are included (D9).
internal static class CryptoPatterns
{
    private const string SignedXmlType = "System.Security.Cryptography.Xml.SignedXml";

    private const string CheckSignatureMethod = "CheckSignature";

    private const string IgnoredDetail = "Here the result is ignored, so every document is accepted, signed or not: act on it.";

    // validate-xml-signature (D1): `SignedXml.CheckSignature()` with no arguments, which trusts the key the document
    // carries, and any `CheckSignature` overload whose result is dropped. Finding on the invocation.
    public static void XmlSignature(WalkContext ctx, string id)
    {
        foreach (var invocation in ctx.Nodes(SyntaxKind.InvocationExpression).OfType<InvocationExpressionSyntax>())
        {
            if (ctx.Model.GetSymbolInfo(invocation).Symbol is not IMethodSymbol { Name: CheckSignatureMethod } method
                || !Symbols.Is(method.ContainingType, SignedXmlType))
            {
                continue;
            }

            if (invocation.Parent is ExpressionStatementSyntax)
            {
                ctx.Report(id, invocation, IgnoredDetail);
            }
            else if (method.Parameters.Length == 0)
            {
                ctx.Report(id, invocation);
            }
            else
            {
                continue;
            }
        }
    }
}
