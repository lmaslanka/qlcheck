using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class XxePatternTests
{
    [Theory]
    [InlineData("var s = new XmlReaderSettings { DtdProcessing = DtdProcessing.Parse };", "DtdProcessing = DtdProcessing.Parse")]
    [InlineData("var s = new XmlReaderSettings(); s.XmlResolver = new XmlUrlResolver();", "s.XmlResolver = new XmlUrlResolver()")]
    [InlineData("var d = new XmlDocument(); d.XmlResolver = new XmlUrlResolver();", "d.XmlResolver = new XmlUrlResolver()")]
    [InlineData("var r = new XmlTextReader(stream); r.DtdProcessing = DtdProcessing.Parse;", "r.DtdProcessing = DtdProcessing.Parse")]
    [InlineData("var s = new XmlReaderSettings { XmlResolver = XmlResolver.FileSystemResolver };", "XmlResolver = XmlResolver.FileSystemResolver")]
    [InlineData("var s = new XmlReaderSettings { XmlResolver = new MyResolver() };", "XmlResolver = new MyResolver()")]
    public void Apply_reports_dtd_processing_and_resolving_resolvers(string statement, string reported)
    {
        var (source, findings) = Run(statement);

        Assert.Equal(MatchFixtures.ColumnOfLast(source, reported), Assert.Single(findings).Column);
    }

    [Theory]
    [InlineData("var s = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit };")]
    [InlineData("var s = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore };")]
    [InlineData("var s = new XmlReaderSettings { XmlResolver = null };")]
    [InlineData("var s = new XmlReaderSettings { XmlResolver = XmlResolver.ThrowingResolver };")]
    [InlineData("var s = new XmlReaderSettings { XmlResolver = new XmlSecureResolver(new XmlUrlResolver(), \"x\") };")]
    [InlineData("var s = new XmlReaderSettings { XmlResolver = resolver };")]
    [InlineData("new XmlDocument().LoadXml(\"<a/>\");")]
    [InlineData("var r = new XmlTextReader(stream);")]
    public void Apply_skips_safe_settings_and_unknown_resolvers(string statement)
    {
        Assert.Empty(Run(statement).Findings);
    }

    private static (string Source, IReadOnlyList<Finding> Findings) Run(string statement)
    {
        var source = $$"""
            #pragma warning disable SYSLIB0047
            using System.IO;
            using System.Xml;

            class MyResolver : XmlUrlResolver { }

            class Parser
            {
                void Parse(Stream stream, XmlResolver resolver)
                {
                    {{statement}}
                }
            }
            """;
        var ctx = MatchFixtures.Context(source);
        XxePattern.Apply(ctx, MatchFixtures.Id);
        return (source, ctx.Findings);
    }
}
