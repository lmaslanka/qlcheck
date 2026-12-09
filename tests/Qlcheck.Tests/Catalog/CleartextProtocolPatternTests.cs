using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class CleartextProtocolPatternTests
{
    [Theory]
    [InlineData("var u = new Uri(\"http://payments.example.io/charge\");", "\"http://payments.example.io/charge\"")]
    [InlineData("var u = \"ftp://files.corp.io/\";", "\"ftp://files.corp.io/\"")]
    [InlineData("var u = \"ws://feed.corp.io\";", "\"ws://feed.corp.io\"")]
    [InlineData("var u = \"telnet://switch.corp.io\";", "\"telnet://switch.corp.io\"")]
    [InlineData("var u = \"amqp://rabbit.corp.io/orders\";", "\"amqp://rabbit.corp.io/orders\"")]
    [InlineData("var c = new SmtpClient { EnableSsl = false };", "EnableSsl = false")]
    [InlineData("var c = new SmtpClient(); c.EnableSsl = false;", "c.EnableSsl = false")]
    public void Apply_reports_a_cleartext_destination(string statement, string reported)
    {
        var (source, findings) = Run(statement);

        Assert.Equal(MatchFixtures.ColumnOfLast(source, reported), Assert.Single(findings).Column);
    }

    [Theory]
    [InlineData("var u = \"https://payments.corp.io\";")]
    [InlineData("var u = \"http://localhost:5000\";")]
    [InlineData("var u = \"http://127.0.0.1\";")]
    [InlineData("var u = \"http://api.localhost\";")]
    [InlineData("var u = \"http://printer.local\";")]
    [InlineData("var u = \"http://example.com\";")]
    [InlineData("var u = \"http://www.example.org/x\";")]
    [InlineData("var u = \"http://shop.example\";")]
    [InlineData("var u = \"http://0.0.0.0:5000\";")]
    [InlineData("var u = \"http://[::]:80\";")]
    [InlineData("var u = \"http://\";")]
    [InlineData("var u = \"http://{0}/x\";")]
    [InlineData("var u = \"http://*:5000\";")]
    [InlineData("var u = \"http://www.w3.org/2001/XMLSchema\";")]
    [InlineData("var u = \"http://schemas.xmlsoap.org/soap/envelope/\";")]
    [InlineData("XNamespace ns = \"http://corp.io/orders\";")]
    [InlineData("var ns = XNamespace.Get(\"http://corp.io/orders\");")]
    [InlineData("new XmlNamespaceManager(new NameTable()).AddNamespace(\"p\", \"http://corp.io/ns\");")]
    [InlineData("var e = new XmlDocument().CreateElement(\"p\", \"order\", \"http://corp.io/ns\");")]
    [InlineData("var c = new SmtpClient { EnableSsl = true };")]
    [InlineData("var c = new SmtpClient { EnableSsl = Flag };")]
    public void Apply_skips_tls_local_example_wildcard_unparsed_and_namespace_urls(string statement)
    {
        Assert.Empty(Run(statement).Findings);
    }

    [Fact]
    public void Apply_skips_namespace_constants_and_attribute_arguments()
    {
        Assert.Empty(Run("var a = OrderNamespace + OrderXmlns + OrderNs;").Findings);
    }

    [Fact]
    public void Apply_reads_xdocument_load_as_a_fetch()
    {
        Assert.Single(Run("var d = XDocument.Load(\"http://feeds.corp.io/rss\");").Findings);
    }

    [Fact]
    public void Apply_skips_test_files()
    {
        Assert.Empty(Run("var u = \"http://payments.corp.io\";", "tests/PaymentTests.cs").Findings);
    }

    private static (string Source, IReadOnlyList<Finding> Findings) Run(string statement, string path = "Repo.cs")
    {
        var source = $$"""
            using System;
            using System.Net.Mail;
            using System.Xml;
            using System.Xml.Linq;

            [System.ComponentModel.Description("http://docs.corp.io/client")]
            class Client
            {
                const string OrderNamespace = "http://corp.io/orders";
                const string OrderXmlns = "http://corp.io/orders/x";
                const string OrderNs = "http://corp.io/orders/n";
                static bool Flag => true;

                void Connect()
                {
                    {{statement}}
                }
            }
            """;
        var ctx = MatchFixtures.Context(source, path: path);
        CleartextProtocolPattern.Apply(ctx, MatchFixtures.Id);
        return (source, ctx.Findings);
    }
}
