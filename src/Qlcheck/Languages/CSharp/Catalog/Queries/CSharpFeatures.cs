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
    private const string IsExternalInitApi = "T:System.Runtime.CompilerServices.IsExternalInit";

    private const string RequiredMemberApi = "T:System.Runtime.CompilerServices.RequiredMemberAttribute";

    private const string TypePrefix = "T:";

    public static CSharpFeature SwitchExpression { get; } = new(LanguageVersion.CSharp8);

    // `x is { } t`.
    public static CSharpFeature RecursivePattern { get; } = new(LanguageVersion.CSharp8);

    // `x ??= y`.
    public static CSharpFeature NullCoalescingAssignment { get; } = new(LanguageVersion.CSharp8);

    public static CSharpFeature NullableReferenceTypes { get; } = new(LanguageVersion.CSharp8);

    // `x is not null`.
    public static CSharpFeature NotPattern { get; } = new(LanguageVersion.CSharp9);

    public static CSharpFeature Records { get; } = new(LanguageVersion.CSharp9);

    // `IsExternalInit`: .NET 5.
    public static CSharpFeature InitAccessor { get; } = new(LanguageVersion.CSharp9, IsExternalInitApi);

    // `RequiredMemberAttribute`: .NET 7.
    public static CSharpFeature RequiredMembers { get; } = new(LanguageVersion.CSharp11, RequiredMemberApi);

    // `[.. source]`.
    public static CSharpFeature CollectionExpression { get; } = new(LanguageVersion.CSharp12);

    public static bool Allow(WalkContext ctx, CSharpFeature feature) => Allow(ctx.Project, ctx.Model.Compilation, feature);

    public static bool Allow(CompilationContext ctx, CSharpFeature feature) => Allow(ctx.Project, ctx.Compilation, feature);

    private static bool Allow(ProjectFacts project, Compilation compilation, CSharpFeature feature) =>
        project.LanguageVersion >= feature.Version
        && (feature.SupportApi is null
            || TargetFrameworks.Allow(project.TargetFrameworks, feature.SupportApi)
            || compilation.Assembly.GetTypeByMetadataName(feature.SupportApi[TypePrefix.Length..]) is not null);
}
