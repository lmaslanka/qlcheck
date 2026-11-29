using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class WeakHashPatternTests
{
    [Theory]
    [InlineData("object M() => MD5.Create();")]
    [InlineData("object M() => SHA1.Create();")]
    [InlineData("object M(byte[] data) => MD5.HashData(data);")]
    [InlineData("object M(byte[] data, byte[] hash) => SHA1.TryHashData(data, hash, out _);")]
    [InlineData("object M(Stream data) => SHA1.HashDataAsync(data);")]
    [InlineData("object M() => new MD5CryptoServiceProvider();")]
    [InlineData("object M() => new SHA1Managed();")]
    [InlineData("SHA1 M() => new SHA1CryptoServiceProvider();")]
    [InlineData("object M() => HashAlgorithm.Create(\"md5\");")]
    [InlineData("object M() => HashAlgorithm.Create(\"System.Security.Cryptography.SHA1\");")]
    [InlineData("object M() => CryptoConfig.CreateFromName(\"SHA-1\");")]
    [InlineData("object M() => CryptoConfig.CreateFromName(Name);")]
    [InlineData("object M() => IncrementalHash.CreateHash(HashAlgorithmName.MD5);")]
    [InlineData("object M() => IncrementalHash.CreateHash(HashAlgorithmName.SHA1);")]
    public void Apply_reports_md5_and_sha1_hashing(string member)
    {
        Assert.Single(Run(member));
    }

    [Theory]
    [InlineData("object M() => new HMACSHA1();")]
    [InlineData("object M() => new HMACMD5();")]
    [InlineData("object M() => SHA256.Create();")]
    [InlineData("object M(byte[] data) => SHA256.HashData(data);")]
    [InlineData("object M() => HashAlgorithm.Create(\"SHA256\");")]
    [InlineData("object M(string name) => HashAlgorithm.Create(name);")]
    [InlineData("object M() => IncrementalHash.CreateHash(HashAlgorithmName.SHA256);")]
    [InlineData("object M() => IncrementalHash.CreateHMAC(HashAlgorithmName.SHA1, new byte[16]);")]
    public void Apply_ignores_strong_hashes_hmacs_and_unknown_names(string member)
    {
        Assert.Empty(Run(member));
    }

    [Fact]
    public void Apply_ignores_a_user_type_named_md5()
    {
        var ctx = MatchFixtures.Context(
            "class MD5 { public static MD5 Create() => new MD5(); } class C { object M() => MD5.Create(); }");
        WeakHashPattern.Apply(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void Apply_reports_md5_create_where_the_call_starts()
    {
        var finding = Assert.Single(Run("object M() => MD5.Create();"));
        Assert.Equal((8, 19), (finding.Line, finding.Column));
    }

    [Fact]
    public void CipherCreate_does_not_report_md5_create()
    {
        var ctx = MatchFixtures.Context(
            "using System.Security.Cryptography; class C { object M() => MD5.Create(); object N() => DES.Create(); }");
        StylePatterns.CipherCreate(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    private static IReadOnlyList<Finding> Run(string member)
    {
        var ctx = MatchFixtures.Context($$"""
            using System.IO;
            using System.Security.Cryptography;

            class C
            {
                private const string Name = "SHA1";

                {{member}}
            }
            """);
        WeakHashPattern.Apply(ctx, MatchFixtures.Id);
        return ctx.Findings;
    }
}
