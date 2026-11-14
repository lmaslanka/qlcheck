using System.Runtime.InteropServices;

namespace Qlcheck.Languages.CSharp.Checks.Coverage;

// qlcheck's per-user cache folder, kept out of the shared temp folder so other users cannot read or plant files in it
// (plan 13): $XDG_CACHE_HOME/qlcheck or ~/.cache/qlcheck on Linux, ~/Library/Caches/qlcheck on macOS, and
// %LOCALAPPDATA%\qlcheck\cache on Windows.
internal static class UserCache
{
    private const string AppFolder = "qlcheck";

    private const string WindowsCacheFolder = "cache";

    private const string XdgCacheHome = "XDG_CACHE_HOME";

    private const string LocalAppData = "LOCALAPPDATA";

    private const UnixFileMode UserOnly = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;

    // The cache folder for one kind of data. Nothing is created; see Create.
    public static string Folder(string name) =>
        Path.Combine(
            Root(CurrentPlatform(), Environment.GetEnvironmentVariable, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)),
            name);

    // Creates the folder and any missing parent. On Unix every folder it creates is readable only by the user; a
    // folder that already exists keeps its mode.
    public static void Create(string folder)
    {
        if (OperatingSystem.IsWindows())
        {
            Directory.CreateDirectory(folder);
            return;
        }

        // Directory.CreateDirectory(path, mode) gives the mode to the last folder only, and missing parents get the
        // default (0755 under the usual umask), so each missing folder is created on its own, outermost first.
        var missing = new Stack<string>();
        for (var path = Path.GetFullPath(folder); !Directory.Exists(path); path = Path.GetDirectoryName(path)!)
        {
            missing.Push(path);
        }

        foreach (var path in missing)
        {
            Directory.CreateDirectory(path, UserOnly);
        }
    }

    internal static string Root(OSPlatform platform, Func<string, string?> variable, string home)
    {
        if (platform == OSPlatform.Windows)
        {
            var local = variable(LocalAppData);
            var baseFolder = string.IsNullOrEmpty(local) ? Path.Combine(home, "AppData", "Local") : local;
            return Path.Combine(baseFolder, AppFolder, WindowsCacheFolder);
        }

        if (platform == OSPlatform.OSX)
        {
            return Path.Combine(home, "Library", "Caches", AppFolder);
        }

        // The XDG spec says a relative XDG_CACHE_HOME is invalid and must be ignored.
        var xdg = variable(XdgCacheHome);
        var cacheHome = string.IsNullOrEmpty(xdg) || !Path.IsPathRooted(xdg) ? Path.Combine(home, ".cache") : xdg;
        return Path.Combine(cacheHome, AppFolder);
    }

    private static OSPlatform CurrentPlatform()
    {
        if (OperatingSystem.IsWindows())
        {
            return OSPlatform.Windows;
        }

        return OperatingSystem.IsMacOS() ? OSPlatform.OSX : OSPlatform.Linux;
    }
}
