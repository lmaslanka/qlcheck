// Copyright (c) qlcheck contributors.
namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// What `JsonConvert.DefaultSettings` sets, ordered so that the strongest claim of a binder wins: none, cannot be
// judged, an allow-list binder.
internal enum JsonDefaultBinder
{
    None,
    Unknown,
    AllowList,
}
