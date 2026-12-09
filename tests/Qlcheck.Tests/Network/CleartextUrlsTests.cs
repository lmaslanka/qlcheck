using Qlcheck.Network;

namespace Qlcheck.Tests;

public sealed class CleartextUrlsTests
{
    [Theory]
    [InlineData("http://payments.corp.io/x", "payments.corp.io")]
    [InlineData("ftp://files.corp.io/", "files.corp.io")]
    [InlineData("ws://feed.corp.io", "feed.corp.io")]
    [InlineData("http://10.0.0.5:5000", "10.0.0.5")]
    [InlineData("amqp://u:p@rabbit.corp.io/vh", "rabbit.corp.io")]
    [InlineData("mqtt://broker.corp.io:1883", "broker.corp.io")]
    [InlineData("redis://cache.corp.io:6379", "cache.corp.io")]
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
    [InlineData("amqps://u:p@rabbit.corp.io/vh")]
    [InlineData("mqtts://broker.corp.io:8883")]
    [InlineData("rediss://cache.corp.io:6380")]
    [InlineData("ldap://dc1.corp.io/DC=corp,DC=io")]
    [InlineData("amqp://localhost")]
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

    [Theory]
    [InlineData("localhost", true)]
    [InlineData("127.0.0.1", true)]
    [InlineData("db.local", true)]
    [InlineData("sql.example.com", true)]
    [InlineData("sql.corp.io", false)]
    [InlineData("10.0.0.5", false)]
    public void IsLocalHost_knows_local_and_example_hosts(string host, bool expected)
    {
        Assert.Equal(expected, CleartextUrls.IsLocalHost(host));
    }
}
