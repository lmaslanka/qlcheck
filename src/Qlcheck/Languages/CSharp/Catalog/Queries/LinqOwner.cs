// Copyright (c) qlcheck contributors.
namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// The class a LINQ operator is declared on (plan 25).
internal enum LinqOwner
{
    Enumerable,
    Queryable,
    EntityFramework,
}
