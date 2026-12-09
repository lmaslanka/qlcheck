using Qlcheck.Network;

namespace Qlcheck.Tests;

public sealed class CleartextUrlsTests
{
    [Theory]
    [InlineData("http://payments.corp.io/x", "payments.corp.io")]
    [InlineData("ftp://files.corp.io/", "files.corp.io")]
    [InlineData("ws://feed.corp.io", "feed.corp.io")]
    [InlineData("http://10.0.0.5:5000", "10.0.0.5")]
    public void Host_returns_the_host_of_a_clear_text_url_to_a_real_host(string value, string host)
    {
        Assert.Equal(host, CleartextUrls.Host(value));
    }

    [Theory]
    [InlineData("https://payments.corp.io/x")]
    [InlineData("http://localhost:5000")]
    [InlineData("http://127.0.0.1")]
    [InlineData("http://[::]:80")]
    [InlineData("http://0.0.0.0:5000")]
    [InlineData("http://printer.local")]
    [InlineData("http://a.svc.cluster.local")]
    [InlineData("http://api.example.com")]
    [InlineData("http://")]
    [InlineData("http://*:5000")]
    public void Host_is_null_for_tls_local_example_and_unparsed_values(string value)
    {
        Assert.Null(CleartextUrls.Host(value));
    }

    [Theory]
    [InlineData("www.w3.org", true)]
    [InlineData("schemas.microsoft.com", true)]
    [InlineData("payments.corp.io", false)]
    public void IsNamespaceHost_knows_xml_and_schema_namespace_hosts(string host, bool expected)
    {
        Assert.Equal(expected, CleartextUrls.IsNamespaceHost(host));
    }
}
