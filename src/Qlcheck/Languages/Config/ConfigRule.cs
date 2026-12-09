// Copyright (c) qlcheck contributors.
namespace Qlcheck.Languages.Config;

// One rule of the config Language: the Check ids it can report and how it finds them in a file. A rule none of whose
// ids is selected is not run.
internal sealed record ConfigRule(IReadOnlyList<string> Ids, Func<ConfigFile, IEnumerable<ConfigHit>> Find);
