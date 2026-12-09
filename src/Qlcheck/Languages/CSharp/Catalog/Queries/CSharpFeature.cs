// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis.CSharp;

namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// A C# feature a row may suggest (plan 36): the version that has it and, for features the compiler lowers onto a
// framework type, the first framework with that type, by metadata name (or the project declares it in source).
internal sealed record CSharpFeature(LanguageVersion Version, ApiAvailability? Support = null, string? SupportType = null);
