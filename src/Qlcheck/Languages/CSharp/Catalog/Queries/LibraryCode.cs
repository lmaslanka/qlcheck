// Copyright (c) qlcheck contributors.
using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// Whether a compilation is library code (plan 31, D5): its output kind is a library, no tree has a top-level statement
// or a `static Main`, and it references no test framework. `Compilation.GetEntryPoint` is null for every
// library-kind compilation, so it cannot tell. Computed once per compilation.
internal static class LibraryCode
{
    private const string MainMethod = "Main";

    private static readonly HashSet<string> TestFrameworks = new(StringComparer.OrdinalIgnoreCase)
    {
        "xunit.core",
        "xunit.v3.core",
        "nunit.framework",
        "Microsoft.VisualStudio.TestPlatform.TestFramework",
        "TUnit.Core",
    };

    private static readonly ConditionalWeakTable<Compilation, StrongBox<bool>> Cache = [];

    public static bool Is(Compilation compilation) => Cache.GetValue(compilation, Compute).Value;

    private static StrongBox<bool> Compute(Compilation compilation) =>
        new(compilation.Options.OutputKind == OutputKind.DynamicallyLinkedLibrary
            && !compilation.ReferencedAssemblyNames.Any(name => TestFrameworks.Contains(name.Name))
            && !compilation.SyntaxTrees.Any(HasEntryPoint));

    private static bool HasEntryPoint(SyntaxTree tree)
    {
        var root = (CompilationUnitSyntax)tree.GetRoot();
        return root.Members.Any(member => member is GlobalStatementSyntax)
            || root.DescendantNodes(node => node is CompilationUnitSyntax or BaseNamespaceDeclarationSyntax or TypeDeclarationSyntax)
                .OfType<MethodDeclarationSyntax>()
                .Any(method => method.Identifier.ValueText == MainMethod && method.Modifiers.Any(SyntaxKind.StaticKeyword));
    }
}
