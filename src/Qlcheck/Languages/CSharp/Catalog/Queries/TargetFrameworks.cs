// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;

namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// Where an API exists, by target framework (plan 24a, D4). Compilations bind against qlcheck's own references, so a
// row that suggests an API first asks whether every target of the project has it, by the symbol or documentation id
// of what it suggests; `FrameworkApis` says when each appeared (plan 40). A loose file (no csproj, no TFM) counts as
// current; a moniker this reader does not know has nothing.
internal static class TargetFrameworks
{
    public static bool Allow(WalkContext ctx, ApiAvailability api) => Allow(ctx.TargetFrameworks, api);

    // Every target has the platform member (plan 40): true for a baseline, source or package member.
    public static bool Allow(WalkContext ctx, ISymbol symbol) => FrameworkApis.Of(symbol) is not { } api || Allow(ctx, api);

    // By documentation id, as `FrameworkApis.IdOf` writes it (plan 40).
    public static bool Allow(WalkContext ctx, string documentationId) => Allow(ctx.TargetFrameworks, documentationId);

    public static bool Allow(IReadOnlyList<string> targetFrameworks, string documentationId) =>
        FrameworkApis.Of(documentationId) is not { } api || Allow(targetFrameworks, api);

    public static bool Allow(IReadOnlyList<string> targetFrameworks, ApiAvailability api) =>
        targetFrameworks.All(tfm => TargetFramework.Parse(tfm) is { } framework && api.Has(framework));
}
