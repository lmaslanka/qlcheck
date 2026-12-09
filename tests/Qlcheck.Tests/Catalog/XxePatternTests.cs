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

    // `XmlResolver.ThrowingResolver` is .NET 7 (plan 40): below it the message sets the resolver to `null`.
    [Theory]
    [InlineData("netstandard2.0", true)]
    [InlineData("net48", true)]
    [InlineData("net6.0", true)]
    [InlineData("net7.0", false)]
    [InlineData("", false)]
    public void Apply_names_ThrowingResolver_only_where_every_target_has_it(string tfms, bool older)
    {
        const string olderMessage = "Do not let this XML parser process DTDs or resolve external resources: a crafted document can then read local files, call internal URLs, or expand entities until memory runs out (XXE). Keep `DtdProcessing.Prohibit` (the default), and leave `XmlResolver` unset or set it to `null`.";

        var finding = Assert.Single(Run("var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Parse };", tfms).Findings);

        Assert.Equal(older ? olderMessage : MatchFixtures.Message, finding.Message);
        Assert.Equal(olderMessage, MatchFixtures.CatalogMessage("no-xxe").Replace("`XmlResolver.ThrowingResolver`", "`null`", StringComparison.Ordinal));
    }

    private static (string Source, IReadOnlyList<Finding> Findings) Run(string statement, string tfms = "")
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
        var ctx = MatchFixtures.Context(source, targetFrameworks: tfms.Split(';', StringSplitOptions.RemoveEmptyEntries));
        XxePattern.Apply(ctx, MatchFixtures.Id);
        return (source, ctx.Findings);
    }
}
