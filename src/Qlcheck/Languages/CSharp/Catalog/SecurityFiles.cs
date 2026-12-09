// Copyright (c) qlcheck contributors.
namespace Qlcheck.Languages.CSharp.Catalog;

// The security configuration rows of plan 30 skip test files and generated code (D1): tests use accept-all
// certificates, `http://localhost` and weak settings on purpose, and generated clients carry endpoints nobody edits.
internal static class SecurityFiles
{
    public static bool IsSkipped(WalkContext ctx) => ctx.IsTestFile || GeneratedFiles.IsGenerated(ctx.Path, ctx.Text);
}
