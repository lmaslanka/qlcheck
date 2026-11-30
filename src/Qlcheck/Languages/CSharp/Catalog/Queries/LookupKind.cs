// Copyright (c) qlcheck contributors.
namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// Which Lookup a call is (plan 18). The EF Core `...Async` forms map to the same kinds.
internal enum LookupKind
{
    First,
    FirstOrDefault,
    Single,
    SingleOrDefault,
    Last,
    LastOrDefault,
    Find,
}
