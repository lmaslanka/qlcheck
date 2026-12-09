using Qlcheck.Languages.CSharp.Catalog;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Tests;

public sealed class HeaderWritesTests
{
    private const string HeaderName = "Content-Security-Policy";

    private const string PropertyName = "ContentSecurityPolicy";

    [Theory]
    [InlineData("headers.ContentSecurityPolicy = \"a\";")]
    [InlineData("headers[\"content-security-POLICY\"] = \"a\";")]
    [InlineData("headers.Append(\"Content-Security-Policy\", \"a\");")]
    [InlineData("headers.Add(\"Content-Security-Policy\", \"a\");")]
    [InlineData("headers.TryAdd(\"Content-Security-Policy\", \"a\");")]
    [InlineData("headers[HeaderNames.ContentSecurityPolicy] = \"a\";")]
    [InlineData("response.Headers.Append(HeaderNames.ContentSecurityPolicy, \"a\");")]
    public void Values_finds_a_value_written_to_the_header(string statement)
    {
        var (write, value) = Assert.Single(HeaderWrites.Values(Context(statement), HeaderName, PropertyName));

        Assert.Equal("\"a\"", value.ToString());
        Assert.Contains(value, write.DescendantNodes());
    }

    [Theory]
    [InlineData("plain[\"Content-Security-Policy\"] = \"a\";")]
    [InlineData("own[\"Content-Security-Policy\"] = \"a\";")]
    [InlineData("own.Append(\"Content-Security-Policy\", \"a\");")]
    [InlineData("headers[\"Content-Security-Policy-Report-Only\"] = \"a\";")]
    [InlineData("headers[HeaderNames.ContentSecurityPolicyReportOnly] = \"a\";")]
    [InlineData("headers.Append(\"X-Frame-Options\", \"a\");")]
    [InlineData("headers[name] = \"a\";")]
    public void Values_skips_other_dictionaries_and_other_headers(string statement)
    {
        Assert.Empty(HeaderWrites.Values(Context(statement), HeaderName, PropertyName));
    }

    private static WalkContext Context(string statement) =>
        MatchFixtures.Context($$"""
            using System.Collections.Generic;
            using Microsoft.AspNetCore.Http;
            using Microsoft.Net.Http.Headers;

            namespace Own
            {
                public interface IHeaderDictionary
                {
                    string this[string key] { get; set; }
                    void Append(string key, string value);
                }
            }

            class SecurityHeaders
            {
                void Add(IHeaderDictionary headers, HttpResponse response, Dictionary<string, string> plain, Own.IHeaderDictionary own, string name)
                {
                    {{statement}}
                }
            }

            {{AspNetCoreStubs.Source}}
            """);
}
