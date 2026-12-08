// Copyright (c) qlcheck contributors.
namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// The first .NET (Core) version with the API, and the first .NET Standard one, if any; .NET Framework never.
internal sealed record ApiAvailability(Version NetCore, Version? NetStandard)
{
    public bool Has(TargetFramework framework) =>
        framework.Family switch
        {
            FrameworkFamily.NetCore => framework.Version >= NetCore,
            FrameworkFamily.NetStandard => NetStandard is not null && framework.Version >= NetStandard,
            _ => false,
        };
}
