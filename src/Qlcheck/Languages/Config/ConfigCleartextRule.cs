// Copyright (c) qlcheck contributors.
using Qlcheck.Languages.Config.Readers;
using Qlcheck.Network;

namespace Qlcheck.Languages.Config;

// config-cleartext-protocol (plan 38): an entry whose value `CleartextUrls.Host` accepts, at the value. Skipped:
// namespace hosts and single-label hosts (compose and cluster service names, D6); keys whose last section starts with
// `$` (`$schema`), the listen addresses `Urls`, `ASPNETCORE_URLS`, `DOTNET_URLS` and `Kestrel:Endpoints:<name>:Url`
// (D7), and XML schema hints; test paths and files with a `Development` name segment (D8). Key sections are split on
// `:` and on the environment-variable form `__`. Documentation links, shown to people and not fetched (plan 42 D11),
// are skipped too: a key path ending in OpenAPI's and AsyncAPI's `termsOfService`, `contact:url`, `license:url` or
// `externalDocs:url`, and in a Helm `Chart.yaml` the top-level `home` and `icon` and `maintainers:url` (a YAML list
// item adds no section). Still reported: `servers:url` and `dependencies:repository`, which are fetched.
internal static class ConfigCleartextRule
{
    private const string Id = "config-cleartext-protocol";

    private const string Development = "Development";

    private const string KestrelSection = "Kestrel";

    private const string EndpointsSection = "Endpoints";

    private const string UrlKey = "Url";

    private const int EndpointUrlSections = 4;

    private const string HelmChart = "Chart.yaml";

    private static readonly HashSet<string> SkippedKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "Urls", "ASPNETCORE_URLS", "DOTNET_URLS", "schemaLocation", "noNamespaceSchemaLocation",
    };

    private static readonly string[][] DocumentationKeys =
    [
        ["termsOfService"], ["contact", "url"], ["license", "url"], ["externalDocs", "url"],
    ];

    private static readonly string[][] ChartDocumentationKeys = [["maintainers", "url"]];

    private static readonly HashSet<string> ChartTopLevelKeys = new(StringComparer.OrdinalIgnoreCase) { "home", "icon" };

    private static readonly char[] NameSeparators = ['.', '-', '_'];

    // `Section:Key`, and the environment-variable form `Section__Key`.
    private static readonly string[] KeySeparators = [":", "__"];

    public static ConfigRule Rule { get; } = new([Id], Find);

    private static IEnumerable<ConfigHit> Find(ConfigFile file) =>
        file.IsTest || IsDevelopment(file.Name)
            ? []
            : from entry in file.Entries
              where IsReported(entry, file.Name)
              select new ConfigHit(Id, entry.Line, entry.Column, string.Empty);

    private static bool IsReported(ConfigEntry entry, string fileName) =>
        CleartextUrls.Host(entry.Value) is { } host
        && !CleartextUrls.IsNamespaceHost(host)
        && !IsSingleLabel(host)
        && !IsSkippedKey(entry.KeyPath)
        && !IsDocumentationKey(entry.KeyPath.Split(KeySeparators, StringSplitOptions.None), fileName);

    // `api` in `http://api:8080`; never an IP address.
    private static bool IsSingleLabel(string host) =>
        Uri.CheckHostName(host) == UriHostNameType.Dns && !host.Contains('.', StringComparison.Ordinal);

    private static bool IsSkippedKey(string keyPath)
    {
        var sections = keyPath.Split(KeySeparators, StringSplitOptions.None);
        var last = sections[^1];
        return last.StartsWith('$')
            || SkippedKeys.Contains(last)
            || (sections.Length >= EndpointUrlSections
                && last.Equals(UrlKey, StringComparison.OrdinalIgnoreCase)
                && sections[^3].Equals(EndpointsSection, StringComparison.OrdinalIgnoreCase)
                && sections[^4].Equals(KestrelSection, StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsDocumentationKey(string[] sections, string fileName) =>
        Array.Exists(DocumentationKeys, key => EndsWith(sections, key))
        || (fileName.Equals(HelmChart, StringComparison.OrdinalIgnoreCase)
            && ((sections.Length == 1 && ChartTopLevelKeys.Contains(sections[0]))
                || Array.Exists(ChartDocumentationKeys, key => EndsWith(sections, key))));

    private static bool EndsWith(string[] sections, string[] key) =>
        sections.Length >= key.Length && sections[^key.Length..].SequenceEqual(key, StringComparer.OrdinalIgnoreCase);

    private static bool IsDevelopment(string name) =>
        Array.Exists(name.Split(NameSeparators), segment => segment.Equals(Development, StringComparison.OrdinalIgnoreCase));
}
