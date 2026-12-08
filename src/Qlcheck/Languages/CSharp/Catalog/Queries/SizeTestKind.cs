// Copyright (c) qlcheck contributors.
namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// What a comparison of a size with 0 or 1 tests (plan 25).
internal enum SizeTestKind
{
    NotEmpty,
    Empty,
    AlwaysTrue,
    AlwaysFalse,
}
