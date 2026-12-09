// Copyright (c) qlcheck contributors.
using Qlcheck.Checks;
using Qlcheck.Languages.Config.Readers;
using Qlcheck.Scan;

namespace Qlcheck.Languages.Config;

// Configuration files as a Language (ADR 0012). Settings JSON, XML config and YAML files are always
// claimed; dotenv files only when git tracks them, because an untracked one is where secrets belong.
// Each file is read once into entries, and a fixed table of rules runs over it: the secret rule
// (ConfigSecretRules) and the non-secret rules. A rule emits Check ids, not secret kinds, and two rules may emit one id
// (config-cleartext-protocol for URLs and for connection strings).
internal sealed class ConfigLanguage : ILanguage
{
    internal const string LanguageId = "config";

    private const string SettingsPrefix = "appsettings";

    private const string JsonExtension = ".json";

    private const string ConfigExtension = ".config";

    private const string YmlExtension = ".yml";

    private const string YamlExtension = ".yaml";

    private const string EnvFile = ".env";

    private const string EnvPrefix = ".env.";

    private static readonly IReadOnlyList<ConfigRule> Rules =
        [ConfigSecretRules.Rule, ConfigCleartextRule.Rule, ConfigConnectionRule.Rule, ConfigCspRule.Rule];

    private readonly Dictionary<string, IReadOnlySet<string>> _tracked = new(StringComparer.Ordinal);

    public string Id => LanguageId;

    public IReadOnlyList<ICheck> Checks => ConfigCatalog.Checks;

    public bool Matches(string path)
    {
        var name = Path.GetFileName(path);
        return FormatOf(name) switch
        {
            Format.DotEnv => IsTracked(path),
            Format.None => false,
            _ => true,
        };
    }

    public RunResult Execute(IReadOnlyList<SourceScan.LoadedSource> files, IReadOnlyList<ICheck> checks, RunInputs inputs) =>
        Execute(files, checks, Rules);

    // Each file is read once; each rule with a selected id runs over it, and a hit reports when its id is selected.
    internal static RunResult Execute(IReadOnlyList<SourceScan.LoadedSource> files, IReadOnlyList<ICheck> checks, IReadOnlyList<ConfigRule> rules)
    {
        var selected = checks.OfType<ConfigCheck>().ToDictionary(check => check.Id, check => check.Message, StringComparer.Ordinal);
        var running = rules.Where(rule => rule.Ids.Any(selected.ContainsKey)).ToList();
        var findings =
            from source in files
            let file = Load(source)
            from rule in running
            from hit in rule.Find(file)
            where selected.ContainsKey(hit.Id)
            select Finding.At(hit.Id, file.Path, hit.Line, hit.Column, Message(selected[hit.Id], hit.Detail));
        return new RunResult(findings.ToList(), []);
    }

    private static string Message(string message, string detail) => detail.Length == 0 ? message : $"{message} {detail}";

    private static ConfigFile Load(SourceScan.LoadedSource source)
    {
        var name = Path.GetFileName(source.FullPath);
        return new ConfigFile(source.File.Path, name, source.File.Text, Read(name, source.File.Text), TestPaths.IsTest(source.File.Path));
    }

    private static IReadOnlyList<ConfigEntry> Read(string name, string text) =>
        FormatOf(name) switch
        {
            Format.Json => JsonSettingsReader.Read(text),
            Format.Xml => XmlConfigReader.Read(text),
            Format.Yaml => YamlReader.Read(text),
            Format.DotEnv => DotEnvReader.Read(text),
            _ => [],
        };

    private static Format FormatOf(string name)
    {
        if (name.StartsWith(SettingsPrefix, StringComparison.OrdinalIgnoreCase) && name.EndsWith(JsonExtension, StringComparison.OrdinalIgnoreCase))
        {
            return Format.Json;
        }

        if (name.EndsWith(ConfigExtension, StringComparison.OrdinalIgnoreCase))
        {
            return Format.Xml;
        }

        if (name.EndsWith(YmlExtension, StringComparison.OrdinalIgnoreCase) || name.EndsWith(YamlExtension, StringComparison.OrdinalIgnoreCase))
        {
            return Format.Yaml;
        }

        return name.Equals(EnvFile, StringComparison.OrdinalIgnoreCase) || name.StartsWith(EnvPrefix, StringComparison.OrdinalIgnoreCase)
            ? Format.DotEnv
            : Format.None;
    }

    // One `git ls-files` per git root per run. Outside a repository, or without git, nothing is tracked.
    private bool IsTracked(string path)
    {
        var full = Path.GetFullPath(path);
        var root = RepoRoot.GitRoot(Path.GetDirectoryName(full) ?? full);
        if (root is null)
        {
            return false;
        }

        if (!_tracked.TryGetValue(root, out var tracked))
        {
            tracked = GitChanges.Tracked(root);
            _tracked[root] = tracked;
        }

        return tracked.Contains(full);
    }

    private enum Format
    {
        None,
        Json,
        Xml,
        Yaml,
        DotEnv,
    }
}
