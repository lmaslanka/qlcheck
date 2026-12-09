// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis.CSharp;

namespace Qlcheck.Languages.CSharp;

// A target framework moniker, read (plan 24a): `netcoreapp3.1`, `net8.0-windows` (the platform suffix is dropped),
// `netstandard2.0`, `net48`. Shared by the nullable annotations, the default language version, the framework symbols
// and the catalog's API gate.
internal readonly record struct TargetFramework(FrameworkFamily Family, Version Version)
{
    private const string NetPrefix = "net";

    private const string NetCoreAppPrefix = "netcoreapp";

    private const string NetStandardPrefix = "netstandard";

    private const int FirstNetMajor = 5;

    private const int ShortFrameworkDigits = 2;

    private const int LongFrameworkDigits = 3;

    private const int FirstCSharp8NetCoreApp = 3;

    // netX.0 defaults to C# 9 + (X - 5) (Microsoft.CSharp.Core.targets).
    private const int FirstNetLanguage = 9;

    private static readonly LanguageVersion Latest = LanguageVersion.Latest.MapSpecifiedToEffectiveVersion();

    // .NET Standard 2.1: C# 8 by default, and the first .NET Standard with `DateTime.UnixEpoch`.
    public static TargetFramework NetStandard21 { get; } = new(FrameworkFamily.NetStandard, Version.Parse("2.1"));

    // Null for a moniker this reader does not know (`monoandroid10`, `net4.8`).
    public static TargetFramework? Parse(string tfm)
    {
        var name = tfm.Split('-')[0].ToLowerInvariant();
        if (name.StartsWith(NetCoreAppPrefix, StringComparison.Ordinal))
        {
            return Of(FrameworkFamily.NetCore, name[NetCoreAppPrefix.Length..]);
        }

        if (name.StartsWith(NetStandardPrefix, StringComparison.Ordinal))
        {
            return Of(FrameworkFamily.NetStandard, name[NetStandardPrefix.Length..]);
        }

        if (!name.StartsWith(NetPrefix, StringComparison.Ordinal))
        {
            return null;
        }

        var rest = name[NetPrefix.Length..];
        if (rest.Contains('.', StringComparison.Ordinal))
        {
            return Of(FrameworkFamily.NetCore, rest) is { Version.Major: >= FirstNetMajor } net ? net : null;
        }

        return FrameworkVersionOf(rest) is { } version ? new TargetFramework(FrameworkFamily.NetFramework, version) : null;
    }

    // The SDK's default C# version for a target framework (plan 33; plan 36 reads the lowest over a project's
    // targets). A platform suffix (`net8.0-windows`) changes nothing; an unknown moniker gets C# 7.3.
    internal static LanguageVersion DefaultLanguageVersion(string tfm) =>
        Parse(tfm) switch
        {
            { Family: FrameworkFamily.NetCore, Version.Major: >= FirstNetMajor and var major } => NetLanguageVersion(major),
            { Family: FrameworkFamily.NetCore, Version.Major: >= FirstCSharp8NetCoreApp } => LanguageVersion.CSharp8,
            { Family: FrameworkFamily.NetStandard, Version: var version } when version >= NetStandard21.Version => LanguageVersion.CSharp8,
            _ => LanguageVersion.CSharp7_3,
        };

    private static LanguageVersion NetLanguageVersion(int major)
    {
        var number = (FirstNetLanguage + major - FirstNetMajor).ToString(System.Globalization.CultureInfo.InvariantCulture);
        return LanguageVersionFacts.TryParse(number, out var version) ? version : Latest;
    }

    private static TargetFramework? Of(FrameworkFamily family, string version) =>
        Version.TryParse(version, out var parsed) ? new TargetFramework(family, parsed) : null;

    // net48 is 4.8, net472 is 4.7.2, net20 is 2.0.
    private static Version? FrameworkVersionOf(string digits)
    {
        if (digits.Length is < ShortFrameworkDigits or > LongFrameworkDigits || !digits.All(char.IsAsciiDigit))
        {
            return null;
        }

        return Version.Parse(string.Join('.', digits.ToCharArray()));
    }
}
