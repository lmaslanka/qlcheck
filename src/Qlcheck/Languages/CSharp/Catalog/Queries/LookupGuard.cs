// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// A `Contains` or `ContainsKey` test used as a condition (plan 16): the call, the collection it asks, the item or key
// it asks about, whether the test is negated with `!`, and whether it is a dictionary's `ContainsKey`.
internal sealed record LookupGuard(
    InvocationExpressionSyntax Call,
    ExpressionSyntax Receiver,
    ExpressionSyntax Item,
    bool Negated,
    bool OnDictionary);
