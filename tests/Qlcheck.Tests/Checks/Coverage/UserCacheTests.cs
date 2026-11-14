using System.Runtime.InteropServices;

namespace Qlcheck.Tests;

public sealed class UserCacheTests
{
    private const string Home = "/home/user";

    private const string XdgCacheHome = "XDG_CACHE_HOME";

    private const string LocalAppData = "LOCALAPPDATA";

    private const string AppFolder = "qlcheck";

    private const string XdgPath = "/var/cache/user";

    private const string LocalAppDataPath = @"C:\Users\user\AppData\Local";

    [Fact]
    public void Linux_root_follows_XDG_CACHE_HOME()
    {
        var root = UserCache.Root(OSPlatform.Linux, Variables((XdgCacheHome, XdgPath)), Home);

        Assert.Equal(Path.Combine(XdgPath, AppFolder), root);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("relative/cache")]
    public void Linux_root_falls_back_to_dot_cache_without_an_absolute_XDG_CACHE_HOME(string? xdg)
    {
        var root = UserCache.Root(OSPlatform.Linux, Variables((XdgCacheHome, xdg)), Home);

        Assert.Equal(Path.Combine(Home, ".cache", AppFolder), root);
    }

    [Fact]
    public void MacOS_root_is_under_Library_Caches()
    {
        var root = UserCache.Root(OSPlatform.OSX, Variables((XdgCacheHome, "/ignored")), Home);

        Assert.Equal(Path.Combine(Home, "Library", "Caches", AppFolder), root);
    }

    [Fact]
    public void Windows_root_is_under_LOCALAPPDATA()
    {
        var root = UserCache.Root(OSPlatform.Windows, Variables((LocalAppData, LocalAppDataPath)), Home);

        Assert.Equal(Path.Combine(LocalAppDataPath, AppFolder, "cache"), root);
    }

    [Fact]
    public void Folder_is_a_named_folder_under_the_root()
    {
        Assert.Equal(CoverageCache.FolderName, Path.GetFileName(UserCache.Folder(CoverageCache.FolderName)));
    }

    [Fact]
    public void Create_makes_every_new_folder_readable_only_by_the_user()
    {
        if (OperatingSystem.IsWindows())
        {
            return; // Windows folders get their access from the parent's ACL, not a mode.
        }

        var parent = Directory.CreateTempSubdirectory("qlcheck_user_cache_");
        try
        {
            var outer = Path.Combine(parent.FullName, AppFolder);
            var inner = Path.Combine(outer, CoverageCache.FolderName);

            UserCache.Create(inner);

            const UnixFileMode UserOnly = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;
            Assert.Equal(UserOnly, File.GetUnixFileMode(outer));
            Assert.Equal(UserOnly, File.GetUnixFileMode(inner));
        }
        finally
        {
            parent.Delete(recursive: true);
        }
    }

    [Fact]
    public void Coverage_cache_files_live_in_the_user_cache_folder()
    {
        var parent = Directory.CreateTempSubdirectory("qlcheck_cache_key_");
        try
        {
            var testDll = Path.Combine(parent.FullName, "Tests.dll");
            var productDll = Path.Combine(parent.FullName, "Product.dll");
            File.WriteAllText(testDll, string.Empty);
            File.WriteAllText(productDll, string.Empty);

            var path = CoverageCache.PathFor(testDll, productDll, "[Product]*");

            Assert.Equal(UserCache.Folder(CoverageCache.FolderName), Path.GetDirectoryName(path));
        }
        finally
        {
            parent.Delete(recursive: true);
        }
    }

    private static Func<string, string?> Variables(params (string Name, string? Value)[] values) =>
        name => Array.Find(values, value => value.Name == name).Value;
}
