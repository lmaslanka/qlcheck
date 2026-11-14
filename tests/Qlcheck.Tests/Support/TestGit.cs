using System.Diagnostics;

namespace Qlcheck.Tests;

// Runs git in a temporary test repository with a fixed identity and no signing.
internal static class TestGit
{
    private const string Quiet = "-q";

    private static readonly string[] Identity =
        ["-c", "user.name=qlcheck", "-c", "user.email=qlcheck@example.com", "-c", "commit.gpgsign=false"];

    public static void Init(string directory) => Run(directory, "init", Quiet);

    public static void Add(string directory, string path) => Run(directory, "add", path);

    public static void CommitAll(string directory)
    {
        Add(directory, ".");
        Run(directory, "commit", Quiet, "-m", "test");
    }

    public static void Run(string directory, params string[] args)
    {
        var info = new ProcessStartInfo("git")
        {
            WorkingDirectory = directory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var arg in Identity.Concat(args))
        {
            info.ArgumentList.Add(arg);
        }

        // The tests run the developer's own git from PATH, as qlcheck itself does.
        // qlcheck-ignore: no-path-resolution checked-on:2026-11-14
        using var process = Process.Start(info)!;
        var stderr = process.StandardError.ReadToEnd();
        process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        Assert.True(process.ExitCode == 0, stderr);
    }
}
