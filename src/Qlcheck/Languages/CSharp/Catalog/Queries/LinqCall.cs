// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;

namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// A resolved LINQ call (plan 25): the operator as declared (the static method, not the reduced extension) and its owner.
internal sealed record LinqCall(IMethodSymbol Method, LinqOwner Owner);
