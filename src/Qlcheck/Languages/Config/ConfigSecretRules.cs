// Copyright (c) qlcheck contributors.
using Qlcheck.Languages.Config.Readers;
using Qlcheck.Secrets;

namespace Qlcheck.Languages.Config;

// The config Language's secret rule: classifies each entry with the shared rules and maps its kind to a config Check,
// then runs a raw-text pass for a token outside any entry, such as a private key block. The name is the last section
// of the key path, and a `Jwt:Key`-style path is a signing-key slot.
internal static class ConfigSecretRules
{
    private const string HardcodedSecret = "config-hardcoded-secret";

    private const string HardcodedCredential = "config-hardcoded-credential";

    private const string DatabasePassword = "config-database-password";

    private const string HardcodedJwtSecret = "config-hardcoded-jwt-secret";

    public static ConfigRule Rule { get; } = new([HardcodedSecret, HardcodedCredential, DatabasePassword, HardcodedJwtSecret], Find);

    // One hit per entry, then one per line for a token no secret hit on that line already reported.
    private static IEnumerable<ConfigHit> Find(ConfigFile file)
    {
        var hits = file.Entries
            .Select(entry => (Hit: Classify(entry, file.IsTest), entry.Line, entry.Column))
            .Where(found => found.Hit is not null)
            .Select(found => new ConfigHit(CheckFor(found.Hit!.Kind), found.Line, found.Column, found.Hit.Detail))
            .ToList();

        var lines = file.Text.Split('\n');
        for (var index = 0; index < lines.Length; index++)
        {
            var number = index + 1;
            if (hits.TrueForAll(found => found.Line != number) && ClassifyLine(lines[index], file.IsTest) is { } hit)
            {
                hits.Add(new ConfigHit(CheckFor(hit.Kind), number, lines[index].Length - lines[index].TrimStart().Length + 1, hit.Detail));
            }
        }

        return hits;
    }

    private static SecretHit? Classify(ConfigEntry entry, bool isTestPath) =>
        SecretRules.Classify(
            name: null,
            entry.KeyPath,
            entry.Value,
            new SecretContext(isTestPath, IsConnectionStringSlot: false, IsSigningKeySlot: false));

    // A line of raw text, for a token outside any entry such as a private key block. Only a known
    // format counts here: without a key there is no name to go on.
    private static SecretHit? ClassifyLine(string line, bool isTestPath) =>
        SecretRules.Classify(null, null, line, new SecretContext(isTestPath, IsConnectionStringSlot: false, IsSigningKeySlot: false))
            is { Kind: SecretKind.Format } hit
            ? hit
            : null;

    private static string CheckFor(SecretKind kind) =>
        kind switch
        {
            SecretKind.JwtKey => HardcodedJwtSecret,
            SecretKind.ConnectionPassword => DatabasePassword,
            SecretKind.Password => HardcodedCredential,
            _ => HardcodedSecret,
        };
}
