using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class WorldAccessibleFilePatternTests
{
    [Theory]
    [InlineData("File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.OtherWrite);", "UnixFileMode.OtherWrite)")]
    [InlineData("Directory.CreateDirectory(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.OtherWrite);", "UnixFileMode.OtherWrite)")]
    [InlineData("var o = new FileStreamOptions { UnixCreateMode = UnixFileMode.UserWrite | UnixFileMode.OtherWrite };", "UnixFileMode.OtherWrite }")]
    [InlineData("var r = new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.WorldSid, null), FileSystemRights.Modify, AccessControlType.Allow);", "new FileSystemAccessRule")]
    [InlineData("var r = new FileSystemAccessRule(\"Everyone\", FileSystemRights.FullControl, AccessControlType.Allow);", "new FileSystemAccessRule")]
    [InlineData("var everyone = new NTAccount(\"Everyone\"); var r = new FileSystemAccessRule(everyone, FileSystemRights.Write, InheritanceFlags.None, PropagationFlags.None, AccessControlType.Allow);", "new FileSystemAccessRule")]
    public void Apply_reports_world_writable_files(string statement, string reported)
    {
        var (source, findings) = Run(statement);

        Assert.Equal(MatchFixtures.ColumnOfLast(source, reported), Assert.Single(findings).Column);
    }

    [Theory]
    [InlineData("File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);")]
    [InlineData("File.SetUnixFileMode(path, UnixFileMode.UserWrite | UnixFileMode.GroupWrite);")]
    [InlineData("var open = (File.GetUnixFileMode(path) & UnixFileMode.OtherWrite) != 0;")]
    [InlineData("File.SetUnixFileMode(path, File.GetUnixFileMode(path) & ~UnixFileMode.OtherWrite);")]
    [InlineData("var r = new FileSystemAccessRule(\"Everyone\", FileSystemRights.FullControl, AccessControlType.Deny);")]
    [InlineData("var r = new FileSystemAccessRule(\"Everyone\", FileSystemRights.ReadAndExecute, AccessControlType.Allow);")]
    [InlineData("var r = new FileSystemAccessRule(\"Administrators\", FileSystemRights.FullControl, AccessControlType.Allow);")]
    [InlineData("var r = new FileSystemAccessRule(\"Everyone\", rights, AccessControlType.Allow);")]
    public void Apply_skips_read_group_tested_denied_and_other_accounts(string statement)
    {
        Assert.Empty(Run(statement).Findings);
    }

    private static (string Source, IReadOnlyList<Finding> Findings) Run(string statement)
    {
        var source = $$"""
            #pragma warning disable CA1416
            using System.IO;
            using System.Security.AccessControl;
            using System.Security.Principal;

            class Storage
            {
                void Prepare(string path, FileSystemRights rights)
                {
                    {{statement}}
                }
            }
            """;
        var ctx = MatchFixtures.Context(source);
        WorldAccessibleFilePattern.Apply(ctx, MatchFixtures.Id);
        return (source, ctx.Findings);
    }
}
