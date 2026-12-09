// Copyright (c) qlcheck contributors.
using Qlcheck.Languages.Config.Readers;

namespace Qlcheck.Languages.Config;

// One configuration file, read once for every rule: its path as reported, its file name, its text, its entries and
// whether it is on a test path.
internal sealed record ConfigFile(string Path, string Name, string Text, IReadOnlyList<ConfigEntry> Entries, bool IsTest)
{
    private const string Development = "Development";

    private static readonly char[] NameSeparators = ['.', '-', '_'];

    // A file name with a `Development` segment (`appsettings.Development.json`, `docker-compose.development.yml`):
    // settings for a developer's machine, which the non-secret rules skip (plan 38 D8).
    public bool IsDevelopment { get; } =
        Array.Exists(Name.Split(NameSeparators), segment => segment.Equals(Development, StringComparison.OrdinalIgnoreCase));
}
