// Copyright (c) qlcheck contributors.
using Qlcheck.Languages.Config.Readers;

namespace Qlcheck.Languages.Config;

// One configuration file, read once for every rule: its path as reported, its file name, its text, its entries and
// whether it is on a test path.
internal sealed record ConfigFile(string Path, string Name, string Text, IReadOnlyList<ConfigEntry> Entries, bool IsTest);
