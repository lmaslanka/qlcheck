using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Tests;

// When each platform API appeared, from the generated index (plan 40, D1-D3).
public sealed class FrameworkApisTests
{
    internal const string Source = """
        using System;
        using System.Collections.Concurrent;
        using System.Collections.Generic;
        using System.IO;
        using System.Security.Authentication;
        using System.Threading;

        class C
        {
            void Own() { }

            void M(string path, CancellationToken token, Dictionary<string, int> map, ConcurrentDictionary<string, int> concurrent, Span<int> span)
            {
                _ = File.ReadAllTextAsync(path, token);
                _ = File.ReadAllText(path);
                _ = SslProtocols.Tls13;
                _ = span.Length;
                _ = map.TryAdd("a", 1);
                _ = concurrent.TryAdd("a", 1);
                Own();
            }
        }
        """;

    private const string Version21 = "2.1";

    // .NET Core 2.1 and .NET Standard 2.1.
    private static readonly ApiAvailability SpanVersions = Api(Version21, Version21, null);

    [Fact]
    public void ReadAllTextAsync_with_a_token_is_net_core_2_0_and_net_standard_2_1_and_no_net_framework()
    {
        Assert.Equal(Api("2.0", Version21, null), FrameworkApis.Of(Bound("File.ReadAllTextAsync(path, token)")));
    }

    [Fact]
    public void Tls13_is_net_core_3_0_and_net_framework_4_8_and_no_net_standard()
    {
        Assert.Equal(Api("3.0", null, "4.8"), FrameworkApis.Of(Bound("SslProtocols.Tls13")));
    }

    [Fact]
    public void Span_is_net_core_2_1_and_net_standard_2_1()
    {
        Assert.Equal(SpanVersions, FrameworkApis.Of(Bound("Span<int>")));
        Assert.Equal(SpanVersions, FrameworkApis.Of("T:System.Span`1"));
    }

    [Fact]
    public void A_member_of_a_new_type_reads_its_types_line()
    {
        Assert.Equal(SpanVersions, FrameworkApis.Of(Bound("span.Length")));
        Assert.Equal(SpanVersions, FrameworkApis.Of("P:System.Span`1.Length"));
    }

    [Fact]
    public void Dictionary_TryAdd_is_net_core_2_0()
    {
        Assert.Equal(Api("2.0", Version21, null), FrameworkApis.Of(Bound("map.TryAdd(\"a\", 1)")));
    }

    [Theory]
    [InlineData("concurrent.TryAdd(\"a\", 1)")]
    [InlineData("File.ReadAllText(path)")]
    [InlineData("Own()")]
    public void A_baseline_or_source_member_is_not_in_the_index(string expression)
    {
        Assert.Null(FrameworkApis.Of(Bound(expression)));
    }

    [Fact]
    public void A_source_declaration_of_a_platform_type_is_not_in_the_index()
    {
        var ctx = MatchFixtures.Context(MatchFixtures.IsExternalInitSource);
        var declared = ctx.Model.Compilation.Assembly.GetTypeByMetadataName("System.Runtime.CompilerServices.IsExternalInit");

        Assert.NotNull(declared);
        Assert.Null(FrameworkApis.Of(declared));
        Assert.NotNull(FrameworkApis.Of("T:System.Runtime.CompilerServices.IsExternalInit"));
    }

    [Fact]
    public void A_generic_type_named_in_its_own_members_has_one_id_whatever_the_metadata()
    {
        Assert.Equal("M:System.Span`1.Slice(System.Int32)~System.Span`1", FrameworkApis.Canonical("M:System.Span`1.Slice(System.Int32)~System.Span{`0}"));
        Assert.Equal(
            "M:System.Collections.Generic.Dictionary`2.GetEnumerator~System.Collections.Generic.Dictionary`2.Enumerator",
            FrameworkApis.Canonical("M:System.Collections.Generic.Dictionary`2.GetEnumerator~System.Collections.Generic.Dictionary`2.Enumerator`0"));
        Assert.Equal(
            "M:System.Collections.Generic.Dictionary`2.GetEnumerator~System.Collections.Generic.Dictionary`2.Enumerator",
            FrameworkApis.Canonical("M:System.Collections.Generic.Dictionary`2.GetEnumerator~System.Collections.Generic.Dictionary{`0,`1}.Enumerator"));
        Assert.Equal("M:C`2.M(System.Collections.Generic.List{`1},``0)", FrameworkApis.Canonical("M:C`2.M(System.Collections.Generic.List{`1},``0)"));
        Assert.Equal("M:C.M``1(System.Collections.Generic.List{``0})", FrameworkApis.Canonical("M:C.M``1(System.Collections.Generic.List{``0})"));
    }

    [Fact]
    public void Span_Slice_is_as_old_as_span_on_net_core()
    {
        var span = MatchFixtures.Context("class C { }").Model.Compilation.GetTypeByMetadataName("System.Span`1");
        var slice = span?.GetMembers("Slice").OfType<IMethodSymbol>().Single(method => method.Parameters.Length == 1);

        Assert.NotNull(slice);
        Assert.Equal(SpanVersions, FrameworkApis.Of(slice));
    }

    [Fact]
    public void The_index_was_built_from_a_pack_at_least_as_new_as_the_running_runtime()
    {
        Assert.True(FrameworkApis.NewestNet.Major >= Environment.Version.Major, $"framework-apis.tsv was built up to .NET {FrameworkApis.NewestNet}; rebuild it with `dotnet run tools/FrameworkApis.cs`");
    }

    // A row names the API it suggests by documentation id, in a const whose name ends in `Api` (plan 40): each one
    // resolves on qlcheck's own platform and has a line, so a typo cannot read as baseline.
    [Fact]
    public void Every_api_a_row_names_resolves_and_is_in_the_index()
    {
        var compilation = MatchFixtures.Context("class C { }").Model.Compilation;
        var ids = typeof(FrameworkApis).Assembly.GetTypes()
            .SelectMany(type => type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static))
            .Where(field => field is { IsLiteral: true } && field.FieldType == typeof(string) && field.Name.EndsWith("Api", StringComparison.Ordinal))
            .Select(field => (string)field.GetRawConstantValue()!)
            .ToList();

        Assert.NotEmpty(ids);
        Assert.All(ids, id =>
        {
            var symbol = DocumentationCommentId.GetFirstSymbolForDeclarationId(id, compilation);
            Assert.True(symbol is not null, $"{id} does not resolve");
            Assert.Equal(id, FrameworkApis.IdOf(symbol));
            Assert.NotNull(FrameworkApis.Of(id));
        });
    }

    internal static ApiAvailability Api(string netCore, string? netStandard, string? netFramework) =>
        new(Version.Parse(netCore), netStandard is null ? null : Version.Parse(netStandard), netFramework is null ? null : Version.Parse(netFramework));

    // The symbol the expression of this text binds to in Source, or the type it names.
    internal static ISymbol Bound(string text, IReadOnlyList<string>? targetFrameworks = null) => Bound(Context(targetFrameworks), text);

    internal static WalkContext Context(IReadOnlyList<string>? targetFrameworks = null) => MatchFixtures.Context(Source, targetFrameworks: targetFrameworks);

    internal static ISymbol Bound(WalkContext ctx, string text)
    {
        var node = ctx.Tree.GetRoot().DescendantNodes().OfType<ExpressionSyntax>().First(expression => expression.ToString() == text);
        var symbol = ctx.Model.GetSymbolInfo(node).Symbol;
        Assert.NotNull(symbol);
        return symbol;
    }
}
