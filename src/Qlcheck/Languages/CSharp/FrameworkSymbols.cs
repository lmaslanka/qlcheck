// Copyright (c) qlcheck contributors.
using System.Globalization;

namespace Qlcheck.Languages.CSharp;

// The preprocessor symbols the SDK defines for a target framework (Microsoft.NET.Sdk.BeforeCommon.targets):
// the family, the version and the _OR_GREATER series over the SDK's known versions (plan 33). Platform
// symbols (WINDOWS, ANDROID) are not modelled.
internal static class FrameworkSymbols
{
    private const string Net = "NET";

    private const string NetCoreApp = "NETCOREAPP";

    private const string NetStandard = "NETSTANDARD";

    private const string NetFramework = "NETFRAMEWORK";

    private const string OrGreater = "_OR_GREATER";

    private const int FirstNetMajor = 5;

    // The SDK's known versions (Microsoft.NET.SupportedTargetFrameworks.props).
    private static readonly string[] NetCoreAppNames = ["1.0", "1.1", "2.0", "2.1", "2.2", "3.0", "3.1"];

    private static readonly string[] NetStandardNames = ["1.0", "1.1", "1.2", "1.3", "1.4", "1.5", "1.6", "2.0", "2.1"];

    private static readonly string[] NetFrameworkNames =
        ["2.0", "3.0", "3.5", "4.0", "4.5", "4.5.1", "4.5.2", "4.6", "4.6.1", "4.6.2", "4.7", "4.7.1", "4.7.2", "4.8", "4.8.1"];

    private static readonly Version[] NetCoreAppVersions = Parse(NetCoreAppNames);

    private static readonly Version[] NetStandardVersions = Parse(NetStandardNames);

    private static readonly Version[] NetFrameworkVersions = Parse(NetFrameworkNames);

    // Nothing for a framework the SDK gives no symbols (or one this reader does not know).
    public static IReadOnlyList<string> For(string tfm) =>
        TargetFramework.Parse(tfm) switch
        {
            { Family: FrameworkFamily.NetCore, Version: var version } when version.Major >= FirstNetMajor => NetSymbols(version),
            { Family: FrameworkFamily.NetCore, Version: var version } => NetCoreAppSymbols(version),
            { Family: FrameworkFamily.NetStandard, Version: var version } =>
                [NetStandard, NetStandard + Underscored(version), .. Series(NetStandard, NetStandardVersions, version, Underscored)],
            { Family: FrameworkFamily.NetFramework, Version: var version } =>
                [NetFramework, Net + Joined(version), .. Series(Net, NetFrameworkVersions, version, Joined)],
            _ => [],
        };

    private static List<string> NetCoreAppSymbols(Version version) =>
        [NetCoreApp, NetCoreApp + Underscored(version), .. Series(NetCoreApp, NetCoreAppVersions, version, Underscored)];

    // net5.0 and later: NET, NETn_0, NETCOREAPP, NET5_0_OR_GREATER up to this one, and every NETCOREAPP version.
    private static List<string> NetSymbols(Version version)
    {
        var majors = Enumerable.Range(FirstNetMajor, version.Major - FirstNetMajor + 1).Select(major => new Version(major, 0));
        return
        [
            Net,
            Net + Underscored(version),
            NetCoreApp,
            .. majors.Select(major => Net + Underscored(major) + OrGreater),
            .. NetCoreAppVersions.Select(known => NetCoreApp + Underscored(known) + OrGreater),
        ];
    }

    private static IEnumerable<string> Series(string family, Version[] known, Version version, Func<Version, string> format) =>
        known.Where(candidate => candidate <= version).Select(candidate => family + format(candidate) + OrGreater);

    private static Version[] Parse(string[] versions) =>
        versions.Select(version => Version.Parse(version)).ToArray();

    private static string Underscored(Version version) =>
        string.Create(CultureInfo.InvariantCulture, $"{version.Major}_{version.Minor}");

    private static string Joined(Version version) =>
        string.Concat(new[] { version.Major, version.Minor, version.Build }.Where(part => part >= 0).Select(part => part.ToString(CultureInfo.InvariantCulture)));
}
