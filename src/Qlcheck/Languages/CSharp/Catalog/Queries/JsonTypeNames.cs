// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// Whether a Json.NET read resolves types named in the data (plan 37, D1, D3): the deserialized type turns type names on
// by attribute, and no allow-list binder is visible at the call. The type is the method's type argument, a `typeof(X)`
// passed as `type` or `objectType`, or the static type of `target`; a type parameter, any other `Type` and the untyped
// overloads give none. From it, each type once, through property and field types, base types, array elements and
// generic arguments (not into `System.*` and `Microsoft.*` types' members): a `JsonContainerAttribute` (`[JsonObject]`,
// `[JsonArray]`, ...) with a constant non-`None` `ItemTypeNameHandling`, or a `[JsonProperty]` with a constant
// non-`None` `TypeNameHandling` or `ItemTypeNameHandling`. The binder: no `settings` argument (or `null`) means the
// default binder. Otherwise the settings, or a `JsonSerializer` receiver, are traced to where they were built
// (`ValueTrace`; `JsonSerializer.Create(settings)` and `CreateDefault(settings)` follow their argument), and that
// object's members (`ObjectSetup`) must not set an allow-list binder (`JsonBinders`). Settings or a serializer that
// cannot be traced (a parameter, a mutable field) are not judged. A `JsonConvert` call and a serializer from
// `CreateDefault` read with `JsonConvert.DefaultSettings` (plan 43, D3, D4): unless their own settings or serializer
// set a binder, an allow-list binder there, or defaults that cannot be judged (`JsonDefaults`), count as a binder.
// `Create(...)` and `new JsonSerializer()` ignore the defaults.
internal static class JsonTypeNames
{
    private const string PropertyAttribute = "Newtonsoft.Json.JsonPropertyAttribute";

    private const string ContainerAttribute = "Newtonsoft.Json.JsonContainerAttribute";

    private const string SerializerType = "Newtonsoft.Json.JsonSerializer";

    private const string SettingsParameter = "settings";

    private const string TargetParameter = "target";

    private const string TypeNameHandling = "TypeNameHandling";

    private const string ItemTypeNameHandling = "ItemTypeNameHandling";

    private static readonly HashSet<string> TypeParameters = new(StringComparer.Ordinal) { "type", "objectType" };

    private static readonly HashSet<string> Factories = new(StringComparer.Ordinal) { "Create", "CreateDefault" };

    private const string CreateDefaultMethod = "CreateDefault";

    private static readonly string[] FrameworkNamespaces = ["System", "Microsoft"];

    public static bool AreRead(SemanticModel model, IInvocationOperation call)
    {
        var bound = model.GetOperation(call.Syntax) as IInvocationOperation ?? call;
        return DeserializedType(bound) is { } type && TurnsOn(type) && !HasBinder(model, bound);
    }

    private static ITypeSymbol? DeserializedType(IInvocationOperation call)
    {
        if (call.TargetMethod.TypeArguments is [var argument])
        {
            return argument;
        }

        var passed = call.Arguments.FirstOrDefault(candidate =>
            candidate is { ArgumentKind: not ArgumentKind.DefaultValue, Parameter.Name: var name } && (TypeParameters.Contains(name) || name == TargetParameter));
        return passed switch
        {
            null => null,
            { Parameter.Name: TargetParameter } => ValueTrace.Unwrapped(passed.Value).Type,
            _ => ValueTrace.Unwrapped(passed.Value) is ITypeOfOperation typeOf ? typeOf.TypeOperand : null,
        };
    }

    private static bool TurnsOn(ITypeSymbol root)
    {
        var seen = new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default);
        var pending = new Queue<ITypeSymbol>([root]);
        while (pending.TryDequeue(out var type))
        {
            if (!seen.Add(type))
            {
                continue;
            }

            foreach (var next in Reached(type))
            {
                pending.Enqueue(next);
            }

            if (type is INamedTypeSymbol named && !IsFramework(named) && Declares(named))
            {
                return true;
            }
        }

        return false;
    }

    // The types a type leads to: an array's elements, generic arguments, and for a type outside the framework its base
    // type and the types of its instance properties and fields.
    private static IEnumerable<ITypeSymbol> Reached(ITypeSymbol type)
    {
        if (type is IArrayTypeSymbol array)
        {
            return [array.ElementType];
        }

        if (type is not INamedTypeSymbol named)
        {
            return [];
        }

        if (IsFramework(named))
        {
            return named.TypeArguments;
        }

        var members = named.GetMembers().Where(member => !member.IsStatic).Select(member => member switch
        {
            IPropertySymbol property => property.Type,
            IFieldSymbol { IsImplicitlyDeclared: false } field => field.Type,
            _ => null,
        }).OfType<ITypeSymbol>();
        return named.BaseType is { } baseType ? [.. named.TypeArguments, .. members, baseType] : [.. named.TypeArguments, .. members];
    }

    // The type's own container attribute, or a property or field of its own with `[JsonProperty]`, turns type names on.
    private static bool Declares(INamedTypeSymbol type) =>
        type.GetAttributes().Any(attribute => Symbols.Is(attribute.AttributeClass, ContainerAttribute) && TurnsOn(attribute, ItemTypeNameHandling))
        || type.GetMembers().Where(member => member is IPropertySymbol or IFieldSymbol && !member.IsStatic)
            .SelectMany(member => member.GetAttributes())
            .Any(attribute => attribute.AttributeClass is { } owner && Symbols.QualifiedName(owner) == PropertyAttribute
                && (TurnsOn(attribute, TypeNameHandling) || TurnsOn(attribute, ItemTypeNameHandling)));

    private static bool TurnsOn(AttributeData attribute, string name) =>
        attribute.NamedArguments.Any(argument => argument.Key == name && argument.Value.Value is int value && value != 0);

    private static bool IsFramework(INamedTypeSymbol type) =>
        type.ContainingNamespace is { IsGlobalNamespace: false } ns && FrameworkNamespaces.Contains(Root(ns).Name, StringComparer.Ordinal);

    private static INamespaceSymbol Root(INamespaceSymbol ns) =>
        ns.ContainingNamespace is { IsGlobalNamespace: false } parent ? Root(parent) : ns;

    // An allow-list binder is set, or the settings or serializer cannot be traced, or the call reads with default
    // settings that bring a binder.
    private static bool HasBinder(SemanticModel model, IInvocationOperation call)
    {
        if (call.Instance is { } serializer)
        {
            var members = serializer.Syntax is ExpressionSyntax receiver ? ObjectSetup.Members(model, receiver, ObjectSetup.Function(call.Syntax)) : [];
            return !IsBinderless(model, ValueTrace.Origin(model, serializer, call.Syntax), call.Syntax, readsDefaults: !JsonBinders.AnySet(model, members))
                || JsonBinders.AnyAllowList(model, members);
        }

        var settings = call.Arguments.FirstOrDefault(passed => passed.Parameter?.Name == SettingsParameter && passed.ArgumentKind != ArgumentKind.DefaultValue);
        var traced = settings is null ? null : ValueTrace.Origin(model, settings.Value, call.Syntax);
        return settings is not null && !IsBinderless(model, traced, call.Syntax, readsDefaults: false) || DefaultBinder(model, traced);
    }

    // Built where it can be seen, without an allow-list binder: `null`, a creation that sets none, or a
    // `JsonSerializer` factory given such settings or none; with `readsDefaults`, a serializer from `CreateDefault` also
    // takes the default settings' binder.
    private static bool IsBinderless(SemanticModel model, IOperation? origin, SyntaxNode use, bool readsDefaults)
    {
        switch (origin)
        {
            case { ConstantValue: { HasValue: true, Value: null } }:
                return true;
            case IObjectCreationOperation { Syntax: BaseObjectCreationExpressionSyntax creation }:
                return !JsonBinders.AnyAllowList(model, ObjectSetup.Members(model, creation));
            case IInvocationOperation { Instance: null, TargetMethod: var factory } invocation when Factories.Contains(factory.Name) && Symbols.QualifiedName(factory.ContainingType) == SerializerType:
                var settings = invocation.Arguments.FirstOrDefault(passed => passed.Parameter?.Name == SettingsParameter);
                var traced = settings is null ? null : ValueTrace.Origin(model, settings.Value, use);
                return (settings is null || IsBinderless(model, traced, use, readsDefaults: false))
                    && !(readsDefaults && factory.Name == CreateDefaultMethod && DefaultBinder(model, traced));
            default:
                return false;
        }
    }

    // The default settings bring a binder, or cannot be judged, and the call's own settings (traced, or none) set none.
    private static bool DefaultBinder(SemanticModel model, IOperation? ownSettings) =>
        JsonDefaults.Binder(model.Compilation) != JsonDefaultBinder.None
        && !(ownSettings is { Syntax: BaseObjectCreationExpressionSyntax creation } && JsonBinders.AnySet(model, ObjectSetup.Members(model, creation)));
}
