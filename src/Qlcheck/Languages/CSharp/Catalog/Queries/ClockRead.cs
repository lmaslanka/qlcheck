// Copyright (c) qlcheck contributors.
namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// Which system clock property a read is (plan 24a).
internal enum ClockRead
{
    DateTimeNow,
    DateTimeUtcNow,
    DateTimeToday,
    DateTimeOffsetNow,
    DateTimeOffsetUtcNow,
}
