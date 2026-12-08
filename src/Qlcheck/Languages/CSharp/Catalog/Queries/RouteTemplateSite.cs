// Copyright (c) qlcheck contributors.
namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// Where a route template sits: an attribute on a type, an attribute on a method, or a minimal-API `Map*` call.
internal enum RouteTemplateSite
{
    Type,
    Method,
    Endpoint,
}
