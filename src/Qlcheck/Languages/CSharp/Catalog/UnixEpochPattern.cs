// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Operations;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// use-unix-epoch (plan 24a): `new DateTime(1970, 1, 1)` with zero time and kind `Utc` or `Unspecified` (D19), and
// `new DateTimeOffset(1970, 1, 1, 0, 0, 0, TimeSpan.Zero)`, target-typed too, arguments by constant value and bound by
// parameter. Only where every target has `UnixEpoch` (.NET Core 2.1, .NET Standard 2.1; D4; plan 40 reads it from the
// index of framework APIs). Generated files are
// skipped. Finding on the creation; replacement `DateTime.UnixEpoch` or `DateTimeOffset.UnixEpoch`.
internal static class UnixEpochPattern
{
    private const int EpochYear = 1970;

    private const int First = 1;

    private const string YearParameter = "year";

    private const string MonthParameter = "month";

    private const string DayParameter = "day";

    private const string KindParameter = "kind";

    private const string OffsetParameter = "offset";

    private const string DateTimeOffsetType = "System.DateTimeOffset";

    private const string TimeSpanType = "System.TimeSpan";

    private const string ZeroField = "Zero";

    private const string DateTimeEpoch = "DateTime.UnixEpoch";

    private const string DateTimeOffsetEpoch = "DateTimeOffset.UnixEpoch";

    private const string DateTimeEpochApi = "F:System.DateTime.UnixEpoch";

    private const string DateTimeOffsetEpochApi = "F:System.DateTimeOffset.UnixEpoch";

    private static readonly HashSet<string> TimeParameters = new(StringComparer.Ordinal) { "hour", "minute", "second", "millisecond", "microsecond" };

    public static void Apply(WalkContext ctx, string id)
    {
        if (GeneratedFiles.IsGenerated(ctx.Path, ctx.Text))
        {
            return;
        }

        foreach (var node in ctx.Nodes(SyntaxKind.ObjectCreationExpression).Concat(ctx.Nodes(SyntaxKind.ImplicitObjectCreationExpression)))
        {
            if (ctx.Model.GetOperation(node) is IObjectCreationOperation { Type: { } type } creation
                && Epoch(type) is var (replacement, api)
                && IsEpoch(creation.Arguments)
                && TargetFrameworks.Allow(ctx, api))
            {
                ctx.ReportWith(id, node, replacement);
            }
        }
    }

    // The replacement and the field it names.
    private static (string Replacement, string Api)? Epoch(ITypeSymbol type) =>
        type.SpecialType == SpecialType.System_DateTime ? (DateTimeEpoch, DateTimeEpochApi) : EpochOfOffset(type);

    private static (string Replacement, string Api)? EpochOfOffset(ITypeSymbol type) =>
        Symbols.QualifiedName(type) == DateTimeOffsetType ? (DateTimeOffsetEpoch, DateTimeOffsetEpochApi) : null;

    private static bool IsEpoch(IEnumerable<IArgumentOperation> arguments)
    {
        var list = arguments.ToList();
        return list.Exists(argument => argument.Parameter?.Name == YearParameter) && list.TrueForAll(IsEpochPart);
    }

    // Each argument holds its part of 1970-01-01T00:00:00 UTC.
    private static bool IsEpochPart(IArgumentOperation argument) =>
        (argument.Parameter?.Name, argument.Value.ConstantValue) switch
        {
            (YearParameter, { HasValue: true, Value: EpochYear }) => true,
            (MonthParameter or DayParameter, { HasValue: true, Value: First }) => true,
            (KindParameter, { HasValue: true, Value: int kind }) => kind is (int)DateTimeKind.Utc or (int)DateTimeKind.Unspecified,
            (OffsetParameter, _) => argument.Value is IFieldReferenceOperation { Field: { Name: ZeroField, ContainingType: var timeSpan } } && Symbols.QualifiedName(timeSpan) == TimeSpanType,
            (var name, { HasValue: true, Value: 0 }) => name is not null && TimeParameters.Contains(name),
            _ => false,
        };
}
