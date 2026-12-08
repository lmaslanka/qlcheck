// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// One route template literal: its expression and constant value, where it sits, the type or method an attribute is on
// (null for an endpoint), and the handler argument of a `Map*` call (null for an attribute and for `MapGroup`).
internal sealed record RouteTemplate(ExpressionSyntax Expression, string Value, RouteTemplateSite Site, ISymbol? Owner, ExpressionSyntax? Handler);
