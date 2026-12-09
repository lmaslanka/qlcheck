// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// json-type-name-handling (plan 30, D12, D13): a constant `TypeNameHandling` other than `None` assigned (initializer
// or statement) to `TypeNameHandling` of Json.NET's `JsonSerializerSettings` or `JsonSerializer`, when the same object
// or receiver (`ObjectSetup`) never gets a `SerializationBinder` or `Binder`, or gets only `null` or
// `new DefaultSerializationBinder()`, which allow every type. Attribute-level settings are not read. Test files and
// generated code are skipped (D1). Finding on the `TypeNameHandling` assignment.
internal static class JsonTypeNameHandlingPattern
{
    private const string HandlingProperty = "TypeNameHandling";

    private const string DefaultBinderType = "Newtonsoft.Json.Serialization.DefaultSerializationBinder";

    private static readonly HashSet<string> Owners = new(StringComparer.Ordinal) { "Newtonsoft.Json.JsonSerializerSettings", "Newtonsoft.Json.JsonSerializer" };

    private static readonly HashSet<string> BinderProperties = new(StringComparer.Ordinal) { "SerializationBinder", "Binder" };

    public static void Apply(WalkContext ctx, string id)
    {
        if (SecurityFiles.IsSkipped(ctx))
        {
            return;
        }

        foreach (var assignment in ctx.Nodes(SyntaxKind.SimpleAssignmentExpression).OfType<AssignmentExpressionSyntax>())
        {
            if (IsTypeNameHandling(ctx.Model, assignment) && !Members(ctx.Model, assignment).Any(member => IsAllowListBinder(ctx.Model, member)))
            {
                ctx.Report(id, assignment);
            }
        }
    }

    private static bool IsTypeNameHandling(SemanticModel model, AssignmentExpressionSyntax assignment) =>
        model.GetSymbolInfo(assignment.Left).Symbol is IPropertySymbol { Name: HandlingProperty, ContainingType: var owner }
        && Owners.Contains(Symbols.QualifiedName(owner))
        && model.GetConstantValue(assignment.Right).Value is int value and not 0;

    // The members the configured object gets: its creation's, for an initializer or a local, and its receiver's.
    private static IEnumerable<(string Name, ExpressionSyntax Value)> Members(SemanticModel model, AssignmentExpressionSyntax assignment)
    {
        if (assignment.Parent is InitializerExpressionSyntax { Parent: BaseObjectCreationExpressionSyntax creation })
        {
            return ObjectSetup.Members(model, creation);
        }

        if (assignment.Left is not MemberAccessExpressionSyntax { Expression: var receiver })
        {
            return [];
        }

        var throughReceiver = ObjectSetup.Members(model, receiver, ObjectSetup.Function(assignment));
        return model.GetSymbolInfo(receiver).Symbol is ILocalSymbol local
            && local.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() is VariableDeclaratorSyntax { Initializer.Value: BaseObjectCreationExpressionSyntax initialized }
            ? throughReceiver.Concat(ObjectSetup.Members(model, initialized))
            : throughReceiver;
    }

    private static bool IsAllowListBinder(SemanticModel model, (string Name, ExpressionSyntax Value) member) =>
        BinderProperties.Contains(member.Name)
        && !model.GetConstantValue(member.Value).HasValue
        && !(model.GetTypeInfo(member.Value).Type is { } type && Symbols.QualifiedName(type) == DefaultBinderType);
}
