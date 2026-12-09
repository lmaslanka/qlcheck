namespace Qlcheck.Tests;

// Opt-in Checks count as disabled at the root; `!id` in a `.qlcheck_disable` turns one on below it (plan 24a, D2).
public sealed class OptInRunTests : IDisposable
{
    private const string HumanFlag = "--human";

    private const string DisableFileName = ".qlcheck_disable";

    private const string TestableClock = "testable-clock";

    private const string DateTimeUtc = "datetime-utc";

    // One type per file: each file gets its own name, since a scan compiles them together.
    private const string Clocked = """
        using System;

        class {0}
        {{
            public DateTime CreatedAt {{ get; set; }}

            public void Place() => CreatedAt = DateTime.Now;
        }}
        """;

    private const string ConfigureAwaitFalse = "configure-await-false";

    private const string Awaiting = """
        using System.Threading.Tasks;

        public class {0}
        {{
            public async Task Load() => await Task.Delay(1);
        }}
        """;

    private readonly string _dir = Directory.CreateTempSubdirectory("qlcheck_optin_").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public void An_opt_in_check_does_not_run_by_default()
    {
        Write("src/Order.cs", Order("Order"));

        Assert.DoesNotContain(TestableClock, Scan());
    }

    [Fact]
    public void A_bang_line_turns_an_opt_in_check_on_only_below_its_folder()
    {
        Write("src/Order.cs", Order("Order"));
        Write("lib/Order.cs", Order("Invoice"));
        Write($"src/{DisableFileName}", $"!{TestableClock}\n");

        var text = Scan();

        Assert.Matches($@"src/Order\.cs:\d+:\d+  {TestableClock}", text);
        Assert.DoesNotMatch($@"lib/Order\.cs:\d+:\d+  {TestableClock}", text);
        Assert.DoesNotMatch($@"src/Order\.cs:\d+:\d+  {DateTimeUtc}", text);
        Assert.Matches($@"lib/Order\.cs:\d+:\d+  {DateTimeUtc}", text);
    }

    [Fact]
    public void The_check_flag_runs_an_opt_in_check_alone()
    {
        Write("src/Order.cs", Order("Order"));

        var text = Scan("--check", TestableClock);

        Assert.Matches($@"src/Order\.cs:\d+:\d+  {TestableClock}", text);
        Assert.DoesNotContain(DateTimeUtc, text);
    }

    [Fact]
    public void Configure_await_false_runs_only_where_a_bang_line_turns_it_on()
    {
        Write("src/Loader.cs", Loader("Loader"));
        Write("lib/Loader.cs", Loader("Reader"));
        Write($"src/{DisableFileName}", $"!{ConfigureAwaitFalse}\n");

        var text = Scan();

        Assert.Matches($@"src/Loader\.cs:\d+:\d+  {ConfigureAwaitFalse}", text);
        Assert.DoesNotMatch($@"lib/Loader\.cs:\d+:\d+  {ConfigureAwaitFalse}", text);
    }

    private static string Loader(string type) => string.Format(System.Globalization.CultureInfo.InvariantCulture, Awaiting, type);

    private static string Order(string type) => string.Format(System.Globalization.CultureInfo.InvariantCulture, Clocked, type);

    private string Scan(params string[] flags)
    {
        var stdout = new StringWriter();
        QlcheckApp.Run([.. flags, HumanFlag, _dir], stdout, new StringWriter());
        return stdout.ToString();
    }

    private void Write(string name, string text)
    {
        var path = Path.Combine(_dir, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }
}
