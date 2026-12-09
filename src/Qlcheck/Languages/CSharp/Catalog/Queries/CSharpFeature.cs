// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis.CSharp;

namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// A C# feature a row may suggest (plan 36): the version that has it and, for features the compiler lowers onto a
// framework type, that type's documentation id (`T:` and its metadata name), which every target has by the index of
// framework APIs (plan 40) or the project declares in source.
internal sealed record CSharpFeature(LanguageVersion Version, string? SupportApi = null);
