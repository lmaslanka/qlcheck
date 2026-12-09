// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// Json.NET binders that limit the types read from `$type` (plan 30, D12; shared by plan 37): a `SerializationBinder`
// or `Binder` set to anything but `null` or `new DefaultSerializationBinder()`, which allow every type.
internal static class JsonBinders
{
    private const string DefaultBinderType = "Newtonsoft.Json.Serialization.DefaultSerializationBinder";

    private static readonly HashSet<string> BinderProperties = new(StringComparer.Ordinal) { "SerializationBinder", "Binder" };

    // One of an object's members (`ObjectSetup`) sets an allow-list binder.
    public static bool AnyAllowList(SemanticModel model, IEnumerable<(string Name, ExpressionSyntax Value)> members) =>
        members.Any(member => IsAllowList(model, member));

    // One of an object's members sets a binder other than `null`, which Json.NET does not copy from settings: such a
    // binder replaces the one in `JsonConvert.DefaultSettings` (plan 43, D3).
    public static bool AnySet(SemanticModel model, IEnumerable<(string Name, ExpressionSyntax Value)> members) =>
        members.Any(member => BinderProperties.Contains(member.Name) && model.GetConstantValue(member.Value) is not { HasValue: true, Value: null });

    private static bool IsAllowList(SemanticModel model, (string Name, ExpressionSyntax Value) member) =>
        BinderProperties.Contains(member.Name)
        && !model.GetConstantValue(member.Value).HasValue
        && !(model.GetTypeInfo(member.Value).Type is { } type && Symbols.QualifiedName(type) == DefaultBinderType);
}
