// Copyright (c) qlcheck contributors.
using Qlcheck.Network;

namespace Qlcheck.Languages.Config;

// config-restrictive-csp (plan 42 D3-D5): an entry whose key path ends in `customHeaders:Content-Security-Policy`
// (IIS adds these headers to every response; the reader names `<customHeaders><add name value/>` by its header, and
// the report-only header does not match) and whose value `ContentSecurityPolicy.IsPermissive` accepts. Test paths and
// `Development` files are skipped, as the other non-secret rules. Finding at the value attribute.
internal static class ConfigCspRule
{
    private const string Id = "config-restrictive-csp";

    private const string PolicyKey = "customHeaders:Content-Security-Policy";

    public static ConfigRule Rule { get; } = new([Id], Find);

    private static IEnumerable<ConfigHit> Find(ConfigFile file) =>
        file.IsTest || file.IsDevelopment
            ? []
            : from entry in file.Entries
              where entry.KeyPath.EndsWith(PolicyKey, StringComparison.OrdinalIgnoreCase) && ContentSecurityPolicy.IsPermissive(entry.Value)
              select new ConfigHit(Id, entry.Line, entry.Column, string.Empty);
}
