// Copyright (c) qlcheck contributors.
using System.Net;

namespace Qlcheck.Network;

// The clear-text URL test every Language shares (plan 38): a value that parses as an absolute `http`, `ftp`, `telnet`,
// `ws`, `amqp`, `mqtt` or `redis` URI (plan 42 D10; their TLS twins and `ldap` are not clear text here) whose host is a
// real destination, not a local host (`localhost`, loopback, `*.localhost`, `*.local`, `*.example`, a wildcard listen
// address) or an example domain. Depends on nothing else in qlcheck and on no Roslyn type (L10); each Language skips
// its own contexts, such as an XML namespace argument or a listen-address key.
internal static class CleartextUrls
{
    private const string SchemasPrefix = "schemas.";

    private static readonly HashSet<string> CleartextSchemes = new(StringComparer.OrdinalIgnoreCase) { "http", "ftp", "telnet", "ws", "amqp", "mqtt", "redis" };

    private static readonly HashSet<string> LocalHosts = new(StringComparer.OrdinalIgnoreCase) { "localhost", "0.0.0.0", "[::]" };

    private static readonly string[] LocalSuffixes = [".localhost", ".local", ".example"];

    private static readonly string[] ExampleDomains = ["example.com", "example.org", "example.net"];

    private static readonly HashSet<string> NamespaceHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "www.w3.org", "json-schema.org", "purl.org", "docs.oasis-open.org", "xmlns.com", "ns.adobe.com",
    };

    // The host of a clear-text URI that is a real destination; null otherwise.
    public static string? Host(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Host.Length > 0 && CleartextSchemes.Contains(uri.Scheme) && !IsLocalHost(uri.Host)
            ? uri.Host
            : null;

    // A host that names XML or JSON schema namespaces, an identifier that is never fetched.
    public static bool IsNamespaceHost(string host) =>
        NamespaceHosts.Contains(host) || host.StartsWith(SchemasPrefix, StringComparison.OrdinalIgnoreCase);

    // A host that is no real destination: local, loopback, a wildcard listen address or an example domain.
    public static bool IsLocalHost(string host) =>
        LocalHosts.Contains(host)
        || Array.Exists(LocalSuffixes, suffix => host.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
        || Array.Exists(ExampleDomains, domain => host.Equals(domain, StringComparison.OrdinalIgnoreCase) || host.EndsWith($".{domain}", StringComparison.OrdinalIgnoreCase))
        || (IPAddress.TryParse(host, out var address) && IPAddress.IsLoopback(address));
}
