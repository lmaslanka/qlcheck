// Copyright (c) qlcheck contributors.
namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// The first .NET (Core), .NET Standard and .NET Framework version with the API; null for a family that has none
// (plan 40, D3: `FrameworkApis` reads all three from its index).
internal sealed record ApiAvailability(Version NetCore, Version? NetStandard, Version? NetFramework = null)
{
    public bool Has(TargetFramework framework) =>
        framework.Family switch
        {
            FrameworkFamily.NetCore => framework.Version >= NetCore,
            FrameworkFamily.NetStandard => NetStandard is not null && framework.Version >= NetStandard,
            FrameworkFamily.NetFramework => NetFramework is not null && framework.Version >= NetFramework,
            _ => false,
        };
}
