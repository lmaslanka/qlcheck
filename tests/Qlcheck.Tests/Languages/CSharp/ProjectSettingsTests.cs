using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Qlcheck.Tests;

public class ProjectSettingsTests
{
    private const string WebSdk = "Microsoft.NET.Sdk.Web";

    private const string TempPrefix = "qlcheck_settings_";

    [Theory]
    [InlineData("enable", NullableContextOptions.Enable)]
    [InlineData("Disable", NullableContextOptions.Disable)]
    [InlineData("WARNINGS", NullableContextOptions.Warnings)]
    [InlineData("annotations", NullableContextOptions.Annotations)]
    public void Load_maps_each_nullable_value(string value, NullableContextOptions expected)
    {
        var settings = Load(Project($"<PropertyGroup><Nullable>{value}</Nullable></PropertyGroup>"));

        Assert.Equal(expected, settings.Nullable);
    }

    [Fact]
    public void Load_defaults_nullable_to_disable_when_missing()
    {
        var settings = Load(Project(string.Empty));

        Assert.Equal(NullableContextOptions.Disable, settings.Nullable);
    }

    [Fact]
    public void Load_inherits_directory_build_props_and_lets_the_csproj_override_it()
    {
        const string props = """
            <Project>
              <PropertyGroup>
                <Nullable>enable</Nullable>
                <OutputType>Exe</OutputType>
              </PropertyGroup>
            </Project>
            """;

        var settings = Load(Project("<PropertyGroup><Nullable>disable</Nullable></PropertyGroup>"), props);

        Assert.Equal(NullableContextOptions.Disable, settings.Nullable);
        Assert.Equal(OutputKind.ConsoleApplication, settings.OutputKind);
    }

    [Fact]
    public void Load_finds_directory_build_props_in_an_ancestor_directory()
    {
        var dir = Directory.CreateTempSubdirectory(TempPrefix);
        try
        {
            File.WriteAllText(
                Path.Combine(dir.FullName, "Directory.Build.props"),
                "<Project><PropertyGroup><Nullable>enable</Nullable></PropertyGroup></Project>");
            var nested = Directory.CreateDirectory(Path.Combine(dir.FullName, "src", "App"));
            var csproj = Path.Combine(nested.FullName, "App.csproj");
            File.WriteAllText(csproj, Project(string.Empty));

            Assert.Equal(NullableContextOptions.Enable, ProjectSettings.Load(csproj).Nullable);
        }
        finally
        {
            dir.Delete(recursive: true);
        }
    }

    [Fact]
    public void Load_ignores_conditioned_properties_and_groups()
    {
        const string body = """
            <PropertyGroup>
              <Nullable>enable</Nullable>
              <Nullable Condition="'$(Configuration)' == 'Debug'">disable</Nullable>
            </PropertyGroup>
            <PropertyGroup Condition="'$(Configuration)' == 'Release'">
              <OutputType>Exe</OutputType>
            </PropertyGroup>
            """;

        var settings = Load(Project(body));

        Assert.Equal(NullableContextOptions.Enable, settings.Nullable);
        Assert.Equal(OutputKind.DynamicallyLinkedLibrary, settings.OutputKind);
    }

    [Theory]
    [InlineData("Exe", OutputKind.ConsoleApplication)]
    [InlineData("WinExe", OutputKind.WindowsApplication)]
    [InlineData("Library", OutputKind.DynamicallyLinkedLibrary)]
    public void Load_maps_output_type(string value, OutputKind expected)
    {
        var settings = Load(Project($"<PropertyGroup><OutputType>{value}</OutputType></PropertyGroup>"));

        Assert.Equal(expected, settings.OutputKind);
    }

    [Theory]
    [InlineData("<Project Sdk=\"Microsoft.NET.Sdk.Web\"></Project>")]
    [InlineData("<Project Sdk=\"Microsoft.NET.Sdk.Worker\"></Project>")]
    [InlineData("<Project Sdk=\"Microsoft.NET.Sdk.BlazorWebAssembly\"></Project>")]
    [InlineData("<Project Sdk=\"microsoft.net.sdk.web\"></Project>")]
    [InlineData("<Project Sdk=\"Microsoft.NET.Sdk.Web/10.0.0\"></Project>")]
    [InlineData("<Project><Sdk Name=\"Microsoft.NET.Sdk.Web\" /></Project>")]
    [InlineData("<Project><Import Project=\"Sdk.props\" Sdk=\"Microsoft.NET.Sdk.Worker\" /></Project>")]
    [InlineData("<Project Sdk=\"Microsoft.NET.Sdk.Razor; Microsoft.NET.Sdk.Web\"></Project>")]
    public void Load_defaults_output_type_to_exe_for_the_app_sdks(string csproj)
    {
        Assert.Equal(OutputKind.ConsoleApplication, Load(csproj).OutputKind);
    }

    [Fact]
    public void Load_lets_the_csproj_but_not_directory_build_props_make_an_app_sdk_project_a_library()
    {
        const string library = "<PropertyGroup><OutputType>Library</OutputType></PropertyGroup>";

        var fromCsproj = Load($"<Project Sdk=\"{WebSdk}\">{library}</Project>");
        var fromProps = Load($"<Project Sdk=\"{WebSdk}\"></Project>", $"<Project>{library}</Project>");

        Assert.Equal(OutputKind.DynamicallyLinkedLibrary, fromCsproj.OutputKind);
        Assert.Equal(OutputKind.ConsoleApplication, fromProps.OutputKind);
    }

    [Theory]
    [InlineData("Microsoft.NET.Sdk")]
    [InlineData("Microsoft.NET.Sdk.Razor")]
    [InlineData("Aspire.AppHost.Sdk")]
    [InlineData("MSTest.Sdk")]
    public void Load_keeps_library_as_the_default_for_other_sdks(string sdk)
    {
        Assert.Equal(OutputKind.DynamicallyLinkedLibrary, Load($"<Project Sdk=\"{sdk}\"></Project>").OutputKind);
    }

    [Fact]
    public void Load_reads_every_sdk_name_without_versions()
    {
        const string csproj = """
            <Project Sdk="Microsoft.NET.Sdk.Razor/1.0; Microsoft.NET.Sdk.Web">
              <Sdk Name="Aspire.AppHost.Sdk" Version="9.0.0" />
              <Import Project="Sdk.props" Sdk="Microsoft.NET.Sdk.Worker" />
            </Project>
            """;

        var settings = Load(csproj);

        Assert.Equal("Microsoft.NET.Sdk.Razor", settings.Sdk);
        Assert.Equal(
            ["Microsoft.NET.Sdk.Razor", "Microsoft.NET.Sdk.Web", "Aspire.AppHost.Sdk", "Microsoft.NET.Sdk.Worker"],
            settings.Sdks);
    }

    [Theory]
    [InlineData("net48", LanguageVersion.CSharp7_3)]
    [InlineData("netstandard2.0", LanguageVersion.CSharp7_3)]
    [InlineData("netcoreapp2.1", LanguageVersion.CSharp7_3)]
    [InlineData("netstandard2.1", LanguageVersion.CSharp8)]
    [InlineData("netcoreapp3.1", LanguageVersion.CSharp8)]
    [InlineData("net5.0", LanguageVersion.CSharp9)]
    [InlineData("net8.0", LanguageVersion.CSharp12)]
    [InlineData("net8.0-windows", LanguageVersion.CSharp12)]
    [InlineData("net9.0", LanguageVersion.CSharp13)]
    [InlineData("net10.0", LanguageVersion.CSharp14)]
    [InlineData("net11.0", LanguageVersion.CSharp14)]
    public void Load_defaults_the_language_version_from_the_target_framework(string tfm, LanguageVersion expected)
    {
        var settings = Load(Project($"<PropertyGroup><TargetFramework>{tfm}</TargetFramework></PropertyGroup>"));

        Assert.Equal(expected, settings.LanguageVersion);
        Assert.Equal(expected, settings.ParseOptions.LanguageVersion);
    }

    [Fact]
    public void Load_uses_the_latest_language_version_with_no_target_framework()
    {
        Assert.Equal(LanguageVersion.CSharp14, Load(Project(string.Empty)).LanguageVersion);
    }

    [Theory]
    [InlineData("13", LanguageVersion.CSharp13)]
    [InlineData("13.0", LanguageVersion.CSharp13)]
    [InlineData("7.3", LanguageVersion.CSharp7_3)]
    [InlineData("Preview", LanguageVersion.Preview)]
    [InlineData("default", LanguageVersion.CSharp14)]
    [InlineData("latest", LanguageVersion.CSharp14)]
    [InlineData("latestMajor", LanguageVersion.CSharp14)]
    [InlineData("15", LanguageVersion.CSharp14)]
    [InlineData("bogus", LanguageVersion.CSharp14)]
    public void Load_reads_an_explicit_lang_version_over_the_framework_default(string value, LanguageVersion expected)
    {
        var settings = Load(Project(
            $"<PropertyGroup><TargetFramework>net8.0</TargetFramework><LangVersion>{value}</LangVersion></PropertyGroup>"));

        Assert.Equal(expected, settings.LanguageVersion);
    }

    [Fact]
    public void Load_inherits_lang_version_from_directory_build_props_and_ignores_conditioned_ones()
    {
        const string props = "<Project><PropertyGroup><LangVersion>12</LangVersion></PropertyGroup></Project>";
        const string conditioned = """
            <PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>
            <PropertyGroup Condition="'$(X)' == 'y'"><LangVersion>9</LangVersion></PropertyGroup>
            """;

        Assert.Equal(LanguageVersion.CSharp12, Load(Project(conditioned), props).LanguageVersion);
        Assert.Equal(
            LanguageVersion.CSharp13,
            Load(Project("<PropertyGroup><LangVersion>13</LangVersion></PropertyGroup>"), props).LanguageVersion);
    }

    [Theory]
    [InlineData("net8.0;net10.0", LanguageVersion.CSharp14)]
    [InlineData("net10.0;netstandard2.0", LanguageVersion.CSharp14)]
    [InlineData("netstandard2.0;net8.0", LanguageVersion.CSharp12)]
    public void Load_parses_a_multi_targeting_project_for_its_newest_language_version(string tfms, LanguageVersion expected)
    {
        var settings = Load(Project($"<PropertyGroup><TargetFrameworks>{tfms}</TargetFrameworks></PropertyGroup>"));

        Assert.Equal(expected, settings.LanguageVersion);
    }

    [Theory]
    [InlineData("net10.0", "NET NET10_0 NETCOREAPP NET5_0_OR_GREATER NET10_0_OR_GREATER NETCOREAPP1_0_OR_GREATER NETCOREAPP3_1_OR_GREATER", "NET11_0_OR_GREATER NETSTANDARD")]
    [InlineData("net8.0-windows", "NET NET8_0 NETCOREAPP NET8_0_OR_GREATER NETCOREAPP2_2_OR_GREATER", "NET9_0_OR_GREATER WINDOWS")]
    [InlineData("netcoreapp3.1", "NETCOREAPP NETCOREAPP3_1 NETCOREAPP1_0_OR_GREATER NETCOREAPP3_1_OR_GREATER", "NET NET5_0_OR_GREATER")]
    [InlineData("netstandard2.0", "NETSTANDARD NETSTANDARD2_0 NETSTANDARD1_0_OR_GREATER NETSTANDARD1_6_OR_GREATER NETSTANDARD2_0_OR_GREATER", "NETSTANDARD2_1_OR_GREATER NET")]
    [InlineData("net48", "NETFRAMEWORK NET48 NET20_OR_GREATER NET472_OR_GREATER NET48_OR_GREATER", "NET481_OR_GREATER NETCOREAPP")]
    [InlineData("net472", "NETFRAMEWORK NET472 NET462_OR_GREATER NET472_OR_GREATER", "NET48_OR_GREATER")]
    public void Load_defines_the_framework_symbols_of_the_parse_framework(string tfm, string defined, string undefined)
    {
        var symbols = Load(Project($"<PropertyGroup><TargetFramework>{tfm}</TargetFramework></PropertyGroup>"))
            .ParseOptions.PreprocessorSymbolNames.ToList();

        Assert.Contains("TRACE", symbols);
        Assert.Contains("DEBUG", symbols);
        Assert.All(defined.Split(' '), symbol => Assert.Contains(symbol, symbols));
        Assert.All(undefined.Split(' '), symbol => Assert.DoesNotContain(symbol, symbols));
    }

    [Theory]
    [InlineData("", "$(DefineConstants);FOO", "TRACE FOO DEBUG", "")]
    [InlineData("", "FOO", "FOO DEBUG", "TRACE")]
    [InlineData("FOO", "", "FOO TRACE DEBUG", "")]
    [InlineData("FOO", "$(DefineConstants);BAR", "FOO TRACE BAR DEBUG", "")]
    [InlineData("FOO", "BAR", "BAR DEBUG", "FOO TRACE")]
    [InlineData("", "$(DefineConstants);$(Other);1BAD;OK", "TRACE OK DEBUG", "$(Other) 1BAD")]
    public void Load_composes_define_constants_as_the_sdk_does(string fromProps, string fromCsproj, string defined, string undefined)
    {
        static string Group(string value) =>
            value.Length == 0 ? string.Empty : $"<PropertyGroup><DefineConstants>{value}</DefineConstants></PropertyGroup>";

        var symbols = Load(Project(Group(fromCsproj)), $"<Project>{Group(fromProps)}</Project>")
            .ParseOptions.PreprocessorSymbolNames.ToList();

        Assert.Equal(defined.Split(' '), symbols);
        Assert.All(undefined.Split(' ', StringSplitOptions.RemoveEmptyEntries), symbol => Assert.DoesNotContain(symbol, symbols));
    }

    [Fact]
    public void Load_drops_the_framework_symbols_when_implicit_framework_defines_are_off()
    {
        var settings = Load(Project(
            "<PropertyGroup><TargetFramework>net10.0</TargetFramework><DisableImplicitFrameworkDefines>true</DisableImplicitFrameworkDefines></PropertyGroup>"));

        Assert.Equal(["TRACE", "DEBUG"], settings.ParseOptions.PreprocessorSymbolNames);
    }

    [Fact]
    public void Load_defines_the_symbols_of_the_framework_a_multi_targeting_project_is_parsed_for()
    {
        var symbols = Load(Project("<PropertyGroup><TargetFrameworks>netstandard2.0;net8.0</TargetFrameworks></PropertyGroup>"))
            .ParseOptions.PreprocessorSymbolNames.ToList();

        Assert.Contains("NET8_0", symbols);
        Assert.DoesNotContain("NETSTANDARD2_0", symbols);
    }

    [Fact]
    public void Load_reads_a_single_target_framework()
    {
        var settings = Load(Project("<PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>"));

        Assert.Equal(["net10.0"], settings.TargetFrameworks);
    }

    [Fact]
    public void Load_splits_target_frameworks()
    {
        var settings = Load(Project(
            "<PropertyGroup><TargetFrameworks> net8.0;net10.0; </TargetFrameworks></PropertyGroup>"));

        Assert.Equal(["net8.0", "net10.0"], settings.TargetFrameworks);
    }

    [Theory]
    [InlineData("<TargetFramework>net10.0</TargetFramework>", true)]
    [InlineData("<TargetFramework>net8.0-windows</TargetFramework>", true)]
    [InlineData("<TargetFramework>netcoreapp3.1</TargetFramework>", true)]
    [InlineData("<TargetFrameworks>netstandard2.0;net8.0</TargetFrameworks>", true)]
    [InlineData("<TargetFrameworks>netstandard2.0;net48</TargetFrameworks>", false)]
    [InlineData("<TargetFramework>netcoreapp2.1</TargetFramework>", false)]
    [InlineData("<TargetFramework>net472</TargetFramework>", false)]
    [InlineData("", true)]
    public void HasNullableAnnotatedTarget_needs_one_target_whose_framework_is_annotated(string property, bool expected)
    {
        var settings = Load(Project($"<PropertyGroup>{property}</PropertyGroup>"));

        Assert.Equal(expected, settings.HasNullableAnnotatedTarget);
    }

    [Fact]
    public void Load_reads_the_sdk_attribute_without_its_version()
    {
        var settings = Load($"<Project Sdk=\"{WebSdk}/1.0.0\"></Project>");

        Assert.Equal(WebSdk, settings.Sdk);
    }

    [Fact]
    public void Load_reads_the_sdk_element()
    {
        var settings = Load($"<Project><Sdk Name=\"{WebSdk}\" /></Project>");

        Assert.Equal(WebSdk, settings.Sdk);
    }

    [Fact]
    public void Load_reads_the_sdk_from_an_import()
    {
        var settings = Load($"<Project><Import Project=\"Sdk.props\" Sdk=\"{WebSdk}\" /></Project>");

        Assert.Equal(WebSdk, settings.Sdk);
    }

    [Theory]
    [InlineData("enable", true)]
    [InlineData("true", true)]
    [InlineData("disable", false)]
    public void Load_reads_implicit_usings(string value, bool expected)
    {
        var settings = Load(Project($"<PropertyGroup><ImplicitUsings>{value}</ImplicitUsings></PropertyGroup>"));

        Assert.Equal(expected, settings.ImplicitUsings);
    }

    [Fact]
    public void Load_reads_using_items_in_order()
    {
        const string body = """
            <ItemGroup>
              <Using Include="Xunit" />
              <Using Remove="System.Linq" />
              <Using Include="System.Text.StringBuilder" Alias="Sb" />
              <Using Include="System.Math" Static="true" />
              <Using Include="System.Console">
                <Static>true</Static>
              </Using>
            </ItemGroup>
            <ItemGroup Condition="'$(X)' == 'y'">
              <Using Include="Ignored" />
            </ItemGroup>
            """;

        var settings = Load(Project(body));

        Assert.Equal(
            [
                new ProjectUsing("Xunit", Remove: false, Alias: null, Static: false),
                new ProjectUsing("System.Linq", Remove: true, Alias: null, Static: false),
                new ProjectUsing("System.Text.StringBuilder", Remove: false, Alias: "Sb", Static: false),
                new ProjectUsing("System.Math", Remove: false, Alias: null, Static: true),
                new ProjectUsing("System.Console", Remove: false, Alias: null, Static: true),
            ],
            settings.Usings);
    }

    [Fact]
    public void Load_reads_using_items_from_directory_build_props_first()
    {
        const string props = "<Project><ItemGroup><Using Include=\"Shared\" /></ItemGroup></Project>";

        var settings = Load(Project("<ItemGroup><Using Include=\"Local\" /></ItemGroup>"), props);

        Assert.Equal(["Shared", "Local"], settings.Usings.Select(item => item.Name));
    }

    [Fact]
    public void Load_reads_framework_references()
    {
        var settings = Load(Project(
            "<ItemGroup><FrameworkReference Include=\"Microsoft.AspNetCore.App\" /></ItemGroup>"));

        Assert.Equal(["Microsoft.AspNetCore.App"], settings.FrameworkReferences);
    }

    [Fact]
    public void Load_reads_properties_from_an_old_style_namespaced_project()
    {
        const string csproj = """
            <Project xmlns="http://schemas.microsoft.com/developer/msbuild/2003">
              <PropertyGroup><OutputType>Exe</OutputType></PropertyGroup>
            </Project>
            """;

        Assert.Equal(OutputKind.ConsoleApplication, Load(csproj).OutputKind);
    }

    [Fact]
    public void Load_keeps_every_unconditioned_property()
    {
        const string props = "<Project><PropertyGroup><PublishAot>true</PublishAot></PropertyGroup></Project>";
        const string groups = """
            <PropertyGroup><EnableRequestDelegateGenerator> true </EnableRequestDelegateGenerator></PropertyGroup>
            <PropertyGroup Condition="'$(Configuration)' == 'Release'"><PublishTrimmed>true</PublishTrimmed></PropertyGroup>
            """;

        var settings = Load(Project(groups), props);

        Assert.Equal(bool.TrueString, settings.Properties["enablerequestdelegategenerator"], ignoreCase: true);
        Assert.Equal(bool.TrueString, settings.Properties["PublishAot"], ignoreCase: true);
        Assert.False(settings.Properties.ContainsKey("PublishTrimmed"));
    }

    private static string Project(string body) => $"<Project Sdk=\"Microsoft.NET.Sdk\">{body}</Project>";

    private static ProjectSettings Load(string csprojXml, string? directoryBuildProps = null)
    {
        var dir = Directory.CreateTempSubdirectory(TempPrefix);
        try
        {
            var csproj = Path.Combine(dir.FullName, "Sample.csproj");
            File.WriteAllText(csproj, csprojXml);
            if (directoryBuildProps is not null)
            {
                File.WriteAllText(Path.Combine(dir.FullName, "Directory.Build.props"), directoryBuildProps);
            }

            return ProjectSettings.Load(csproj);
        }
        finally
        {
            dir.Delete(recursive: true);
        }
    }
}
