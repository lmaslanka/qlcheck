using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Qlcheck.Languages.CSharp;

internal static class CSharpTrees
{
    // Without options a file parses with the latest language version and no preprocessor symbols, as a file
    // outside any project does (plan 33).
    public static SyntaxTree Parse(SourceFile file, CSharpParseOptions? options = null) =>
        CSharpSyntaxTree.ParseText(file.Text, options, path: file.Path);
}
