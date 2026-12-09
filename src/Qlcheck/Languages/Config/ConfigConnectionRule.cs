// Copyright (c) qlcheck contributors.
using Qlcheck.Languages.Config.Readers;
using Qlcheck.Network;
using Qlcheck.Secrets;

namespace Qlcheck.Languages.Config;

// Connection-string TLS (plan 42 D6-D9): in a value `ConnectionStrings.Pairs` reads, `Encrypt` set to `false`, `no` or
// `optional` reports config-cleartext-protocol and `TrustServerCertificate` set to `true` or `yes` reports
// config-verify-server-certificate (Microsoft.Data.SqlClient's keys; Npgsql takes the same `Trust Server Certificate`).
// Keys are compared case-insensitively with spaces removed. Skipped when the first `Server`, `Data Source` or `Host`
// names a local host (`.`, `(local)`, `(localdb)`, `CleartextUrls.IsLocalHost`) or a single-label one (a compose or
// cluster service name, plan 38 D6), after its `tcp:`/`np:`/`lpc:` prefix, `,port` and `\instance` are removed; and
// on test paths and `Development` files. One Finding per Check at the entry, no detail.
internal static class ConfigConnectionRule
{
    private const string Cleartext = "config-cleartext-protocol";

    private const string VerifyCertificate = "config-verify-server-certificate";

    private const string EncryptKey = "encrypt";

    private const string TrustKey = "trustservercertificate";

    private const char PortSeparator = ',';

    private const char InstanceSeparator = '\\';

    private static readonly HashSet<string> HostKeys = new(StringComparer.OrdinalIgnoreCase) { "server", "datasource", "host" };

    private static readonly HashSet<string> EncryptOff = new(StringComparer.OrdinalIgnoreCase) { "false", "no", "optional" };

    private static readonly HashSet<string> TrustOn = new(StringComparer.OrdinalIgnoreCase) { "true", "yes" };

    private static readonly HashSet<string> LocalServers = new(StringComparer.OrdinalIgnoreCase) { ".", "(local)", "(localdb)" };

    private static readonly string[] ProtocolPrefixes = ["tcp:", "np:", "lpc:"];

    public static ConfigRule Rule { get; } = new([Cleartext, VerifyCertificate], Find);

    private static IEnumerable<ConfigHit> Find(ConfigFile file) =>
        file.IsTest || file.IsDevelopment ? [] : file.Entries.SelectMany(Hits);

    private static IEnumerable<ConfigHit> Hits(ConfigEntry entry)
    {
        if (ConnectionStrings.Pairs(entry.Value) is not { } found)
        {
            return [];
        }

        var pairs = found.Select(pair => (Key: pair.Key.Replace(" ", string.Empty, StringComparison.Ordinal), pair.Value)).ToList();
        if (pairs.Where(pair => HostKeys.Contains(pair.Key)).Select(pair => pair.Value).FirstOrDefault() is { } server && IsLocal(server))
        {
            return [];
        }

        var hits = new List<ConfigHit>();
        if (pairs.Exists(pair => Is(pair, EncryptKey, EncryptOff)))
        {
            hits.Add(new ConfigHit(Cleartext, entry.Line, entry.Column, string.Empty));
        }

        if (pairs.Exists(pair => Is(pair, TrustKey, TrustOn)))
        {
            hits.Add(new ConfigHit(VerifyCertificate, entry.Line, entry.Column, string.Empty));
        }

        return hits;
    }

    private static bool Is((string Key, string Value) pair, string key, HashSet<string> values) =>
        pair.Key.Equals(key, StringComparison.OrdinalIgnoreCase) && values.Contains(pair.Value);

    private static bool IsLocal(string server)
    {
        var host = Array.Find(ProtocolPrefixes, prefix => server.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) is { } protocol
            ? server[protocol.Length..]
            : server;
        host = host.Split(PortSeparator)[0].Split(InstanceSeparator)[0].Trim();
        return LocalServers.Contains(host) || CleartextUrls.IsLocalHost(host) || ConfigCleartextRule.IsSingleLabel(host);
    }
}
