// Copyright (c) qlcheck contributors.
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Qlcheck.Languages.CSharp.Catalog;

// hardcoded-ip (plan 30, D2, D6): a string literal (interpolated strings are not read) that is a routable address: an
// IPv4 dotted quad or an IPv6 address with at least two colons, with an optional port (`"10.0.0.7:8080"`,
// `"[2001:4860::8888]:443"`), or an absolute URI whose host is an address. Loopback, unspecified, broadcast, the
// documentation ranges, the cloud metadata address and netmasks are skipped, as are version contexts (`new Version`,
// `Version.Parse`/`TryParse`, the assembly version attributes; matched by name, the engine is Syntax). Test files and
// generated code are skipped (D1). Finding on the literal.
internal static partial class HardcodedIpPattern
{
    private const string VersionType = "Version";

    private const int Ipv4Bytes = 4;

    private const byte MetadataFirst = 169;

    private const byte MetadataSecond = 254;

    private static readonly HashSet<string> VersionMethods = new(StringComparer.Ordinal) { "Parse", "TryParse" };

    private static readonly HashSet<string> VersionAttributes = new(StringComparer.Ordinal)
    {
        "AssemblyVersion", "AssemblyFileVersion", "AssemblyInformationalVersion",
        "AssemblyVersionAttribute", "AssemblyFileVersionAttribute", "AssemblyInformationalVersionAttribute",
    };

    private const int MinIpv6Colons = 2;

    private const string Ipv4Group = "v4";

    private const string Ipv6Group = "v6";

    // The IPv4 documentation ranges (RFC 5737).
    private static readonly string[] DocumentationPrefixes = ["192.0.2.", "198.51.100.", "203.0.113."];

    // 2001:db8::/32 (RFC 3849).
    private static readonly byte[] Ipv6Documentation = [0x20, 0x01, 0x0D, 0xB8];

    public static void Apply(WalkContext ctx, string id)
    {
        if (SecurityFiles.IsSkipped(ctx))
        {
            return;
        }

        foreach (var literal in ctx.Nodes(SyntaxKind.StringLiteralExpression).OfType<LiteralExpressionSyntax>())
        {
            if (Address(literal.Token.ValueText) is { } address && !IsReserved(address) && !InVersionContext(literal))
            {
                ctx.Report(id, literal);
            }
        }
    }

    // The address the whole value names: an address, an address with a port, or a URI's host.
    private static IPAddress? Address(string value)
    {
        if (Plain(value) is { } plain)
        {
            return plain;
        }

        if (WithPort().Match(value) is { Success: true } match)
        {
            return Plain(match.Groups[Ipv4Group].Success ? match.Groups[Ipv4Group].Value : match.Groups[Ipv6Group].Value);
        }

        return Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.HostNameType is UriHostNameType.IPv4 or UriHostNameType.IPv6
            && IPAddress.TryParse(uri.DnsSafeHost, out var host)
            ? host
            : null;
    }

    // A dotted quad, or an IPv6 address with at least two colons; the shape comes first because `TryParse` takes "1.2".
    private static IPAddress? Plain(string value)
    {
        var shaped = Ipv4().IsMatch(value) || value.Count(character => character == ':') >= MinIpv6Colons;
        return shaped && IPAddress.TryParse(value, out var address) ? address : null;
    }

    private static bool IsReserved(IPAddress address)
    {
        if (IPAddress.IsLoopback(address) || address.Equals(IPAddress.Any) || address.Equals(IPAddress.IPv6Any) || address.Equals(IPAddress.Broadcast))
        {
            return true;
        }

        var bytes = address.GetAddressBytes();
        return address.AddressFamily == AddressFamily.InterNetwork
            ? IsReservedIpv4(address.ToString(), bytes)
            : bytes.AsSpan(0, Ipv6Documentation.Length).SequenceEqual(Ipv6Documentation);
    }

    private static bool IsReservedIpv4(string text, byte[] bytes) =>
        Array.Exists(DocumentationPrefixes, prefix => text.StartsWith(prefix, StringComparison.Ordinal))
        || bytes is [MetadataFirst, MetadataSecond, MetadataFirst, MetadataSecond]
        || IsNetmask(bytes);

    // Ones then zeros, such as 255.255.255.0.
    private static bool IsNetmask(byte[] bytes)
    {
        var value = 0U;
        for (var index = 0; index < Ipv4Bytes; index++)
        {
            value = (value << 8) | bytes[index];
        }

        var inverted = ~value;
        return (inverted & (inverted + 1)) == 0;
    }

    private static bool InVersionContext(LiteralExpressionSyntax literal) =>
        literal.Parent switch
        {
            ArgumentSyntax { Parent.Parent: BaseObjectCreationExpressionSyntax creation } => creation is ObjectCreationExpressionSyntax { Type: var type } && LastName(type) == VersionType,
            ArgumentSyntax { Parent.Parent: InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Expression: var receiver, Name.Identifier.ValueText: var method } } }
                => VersionMethods.Contains(method) && receiver is NameSyntax name && LastName(name) == VersionType,
            AttributeArgumentSyntax { Parent.Parent: AttributeSyntax attribute } => VersionAttributes.Contains(LastName(attribute.Name)),
            _ => false,
        };

    private static string LastName(TypeSyntax type) =>
        type switch
        {
            QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
            AliasQualifiedNameSyntax alias => alias.Name.Identifier.ValueText,
            SimpleNameSyntax simple => simple.Identifier.ValueText,
            _ => string.Empty,
        };

    [GeneratedRegex(@"^\d{1,3}(\.\d{1,3}){3}$")]
    private static partial Regex Ipv4();

    [GeneratedRegex(@"^(?:(?<v4>\d{1,3}(?:\.\d{1,3}){3})|\[(?<v6>[0-9A-Fa-f:.]+)\]):\d{1,5}$")]
    private static partial Regex WithPort();
}
