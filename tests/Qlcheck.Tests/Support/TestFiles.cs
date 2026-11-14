namespace Qlcheck.Tests;

// File contents and names that several test classes write or filter on.
internal static class TestFiles
{
    // The smallest project file MSBuild accepts: no properties, no items.
    internal const string EmptyProject = "<Project></Project>";

    internal const string CSharpExtension = ".cs";
}
