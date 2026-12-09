// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// Where a C# feature compiles (plan 36, D2 and D7), the language-version sibling of TargetFrameworks. A row that
// suggests newer syntax first asks whether every target of the project compiles with a C# version that has it
// (ProjectFacts.LanguageVersion, the oldest). `init` and `required` also need compiler-support types: every target
// has them, or the project declares them in source. Compilations bind against qlcheck's own references, so the
// types are looked up in the source assembly only.
internal static class CSharpFeatures
{
    public static CSharpFeature SwitchExpression { get; } = new(LanguageVersion.CSharp8);

    // `x is { } t`.
    public static CSharpFeature RecursivePattern { get; } = new(LanguageVersion.CSharp8);

    // `x ??= y`.
    public static CSharpFeature NullCoalescingAssignment { get; } = new(LanguageVersion.CSharp8);

    public static CSharpFeature NullableReferenceTypes { get; } = new(LanguageVersion.CSharp8);

    // `x is not null`.
    public static CSharpFeature NotPattern { get; } = new(LanguageVersion.CSharp9);

    public static CSharpFeature Records { get; } = new(LanguageVersion.CSharp9);

    public static CSharpFeature InitAccessor { get; } =
        new(LanguageVersion.CSharp9, TargetFrameworks.Net5, "System.Runtime.CompilerServices.IsExternalInit");

    public static CSharpFeature RequiredMembers { get; } =
        new(LanguageVersion.CSharp11, TargetFrameworks.Net7, "System.Runtime.CompilerServices.RequiredMemberAttribute");

    // `[.. source]`.
    public static CSharpFeature CollectionExpression { get; } = new(LanguageVersion.CSharp12);

    public static bool Allow(WalkContext ctx, CSharpFeature feature) => Allow(ctx.Project, ctx.Model.Compilation, feature);

    public static bool Allow(CompilationContext ctx, CSharpFeature feature) => Allow(ctx.Project, ctx.Compilation, feature);

    private static bool Allow(ProjectFacts project, Compilation compilation, CSharpFeature feature) =>
        project.LanguageVersion >= feature.Version
        && (feature.Support is null
            || TargetFrameworks.Allow(project.TargetFrameworks, feature.Support)
            || (feature.SupportType is not null && compilation.Assembly.GetTypeByMetadataName(feature.SupportType) is not null));
}
