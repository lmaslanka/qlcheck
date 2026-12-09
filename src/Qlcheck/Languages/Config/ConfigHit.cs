// Copyright (c) qlcheck contributors.
namespace Qlcheck.Languages.Config;

// One hit from a config rule: the Check it reports, its 1-based position, and a detail appended to the row's message
// (empty for none).
internal sealed record ConfigHit(string Id, int Line, int Column, string Detail);
