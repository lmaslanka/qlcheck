namespace Qlcheck.ArchitectureTests.Support;

using Microsoft.CodeAnalysis.CSharp.Syntax;

/// <summary>A parsed C# source file, identified by its path relative to the repo root.</summary>
public sealed record CSharpFile(string RelativePath, CompilationUnitSyntax Root);
