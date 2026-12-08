// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// A comparison of a size with the literal 0 or 1 (plan 25): the size side, without parentheses, and what it tests.
internal sealed record SizeTest(ExpressionSyntax Size, SizeTestKind Kind);
