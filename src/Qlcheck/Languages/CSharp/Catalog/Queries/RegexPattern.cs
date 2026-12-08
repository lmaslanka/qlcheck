// Copyright (c) qlcheck contributors.
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis.Operations;

namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// A constant regular expression a call passes (plan 24a): the argument, its pattern and the options the call gives it.
internal sealed record RegexPattern(IArgumentOperation Argument, string Pattern, RegexOptions Options);
