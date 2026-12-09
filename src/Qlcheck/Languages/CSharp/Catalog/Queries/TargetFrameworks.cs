// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;

namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// Where an API exists, by target framework (plan 24a, D4). Compilations bind against qlcheck's own references, so a
// row that suggests an API first asks whether every target of the project has it. A loose file (no csproj, no TFM)
// counts as current; a moniker this reader does not know has nothing.
internal static class TargetFrameworks
{
    // .NET Core 2.0 and .NET Standard 2.1: `Dictionary.TryAdd` and `CollectionExtensions` (`GetValueOrDefault`,
    // `TryAdd` on any dictionary) (plan 36, D8).
    public static ApiAvailability NetCore20 { get; } = new(Version.Parse("2.0"), TargetFramework.NetStandard21.Version);

    // .NET Core 2.1 and .NET Standard 2.1: `DateTime.UnixEpoch`, the `char` overloads of `string`.
    public static ApiAvailability NetCore21 { get; } = new(TargetFramework.NetStandard21.Version, TargetFramework.NetStandard21.Version);

    // .NET Core 3.0: ranges over strings and arrays.
    public static ApiAvailability NetCore30 { get; } = new(Version.Parse("3.0"), null);

    // .NET Core 3.0 and .NET Standard 2.1: `DisposeAsync` and the async ADO.NET additions (plan 39).
    public static ApiAvailability NetCore30Standard21 { get; } = new(NetCore30.NetCore, TargetFramework.NetStandard21.Version);

    // .NET 5: `IsExternalInit`, which `init` accessors need (plan 36).
    public static ApiAvailability Net5 { get; } = new(Version.Parse("5.0"), null);

    // .NET 6: `TimeZoneInfo` IANA conversion, `string.Create` with a handler.
    public static ApiAvailability Net6 { get; } = new(Version.Parse("6.0"), null);

    // .NET 7: `RequiredMemberAttribute`, which `required` members need, and `[JsonRequired]` (plan 36).
    public static ApiAvailability Net7 { get; } = new(Version.Parse("7.0"), null);

    // .NET 8: `TextWriter.FlushAsync(CancellationToken)` (plan 39).
    public static ApiAvailability Net8 { get; } = new(Version.Parse("8.0"), null);

    // .NET 10: the async ZIP APIs (plan 39).
    public static ApiAvailability Net10 { get; } = new(Version.Parse("10.0"), null);

    public static bool Allow(WalkContext ctx, ApiAvailability api) => Allow(ctx.TargetFrameworks, api);

    // Every target has the platform member (plan 40): true for a baseline, source or package member.
    public static bool Allow(WalkContext ctx, ISymbol symbol) => FrameworkApis.Of(symbol) is not { } api || Allow(ctx, api);

    // By documentation id, as `FrameworkApis.IdOf` writes it (plan 40).
    public static bool Allow(WalkContext ctx, string documentationId) =>
        FrameworkApis.Of(documentationId) is not { } api || Allow(ctx, api);

    public static bool Allow(IReadOnlyList<string> targetFrameworks, ApiAvailability api) =>
        targetFrameworks.All(tfm => TargetFramework.Parse(tfm) is { } framework && api.Has(framework));
}
