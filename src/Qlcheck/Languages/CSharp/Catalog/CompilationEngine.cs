// Copyright (c) qlcheck contributors.
namespace Qlcheck.Languages.CSharp.Catalog;

internal static class CompilationEngine
{
    // The compiler diagnostics each compiler-backed row reports. The rows read their ids here, and no-inline-suppression
    // names the rows a `#pragma warning disable` hides, so the two cannot fall out of step (plan 22).
    public static IReadOnlyDictionary<string, string[]> CompilerIds { get; } = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["non-nullable-uninitialized"] = ["CS8618"],
        ["null-dereference"] = ["CS8602", "CS8605", "CS8670"],
        ["nullable-argument"] = ["CS8604"],
        ["nullable-assignment"] = ["CS8600", "CS8601", "CS8625"],
        ["nullable-return"] = ["CS8603"],
        ["unassigned-member"] = [UnassignedMemberPattern.NeverAssignedId],
        ["unused-using"] = [UnusedUsingPattern.UnusedUsingDiagnostic],
    };

    public static CompilationRow[] Rows { get; } =
    [
        new CompilationRow
        {
            Id = "magic-literal-shared",
            Class = CheckClass.Compilation,
            Apply = ctx => MagicLiteralSharedPattern.Apply(ctx, "magic-literal-shared"),
        },
        new CompilationRow
        {
            Id = "non-nullable-uninitialized",
            Class = CheckClass.Compilation,
            Apply = ctx => NullablePattern.Apply(ctx, "non-nullable-uninitialized", CompilerIds["non-nullable-uninitialized"]),
        },
        new CompilationRow
        {
            Id = "null-dereference",
            Class = CheckClass.Compilation,
            Apply = ctx => NullablePattern.Apply(ctx, "null-dereference", CompilerIds["null-dereference"]),
        },
        new CompilationRow
        {
            Id = "nullable-argument",
            Class = CheckClass.Compilation,
            Apply = ctx => NullablePattern.Apply(ctx, "nullable-argument", CompilerIds["nullable-argument"]),
        },
        new CompilationRow
        {
            Id = "nullable-assignment",
            Class = CheckClass.Compilation,
            Apply = ctx => NullablePattern.Apply(ctx, "nullable-assignment", CompilerIds["nullable-assignment"]),
        },
        new CompilationRow
        {
            Id = "nullable-return",
            Class = CheckClass.Compilation,
            Apply = ctx => NullablePattern.Apply(ctx, "nullable-return", CompilerIds["nullable-return"]),
        },
        new CompilationRow
        {
            Id = "required-value-input",
            Class = CheckClass.Compilation,
            Apply = ctx => RequiredValueInputPattern.Apply(ctx, "required-value-input"),
        },
        new CompilationRow
        {
            Id = "unassigned-member",
            Class = CheckClass.Compilation,
            Apply = ctx => UnassignedMemberPattern.Apply(ctx, "unassigned-member"),
        },
        new CompilationRow
        {
            Id = "unused-using",
            Class = CheckClass.Compilation,
            Apply = ctx => UnusedUsingPattern.Apply(ctx, "unused-using"),
        },
    ];

    public static void Apply(CompilationContext ctx, IReadOnlySet<string> selected)
    {
        foreach (var row in Rows)
        {
            if (selected.Contains(row.Id))
            {
                row.Apply(ctx);
            }
        }
    }
}
