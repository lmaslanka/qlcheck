// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Languages.CSharp.Catalog;

// required-value-input (plan 29, D8): a public instance property with a `set` or `init` (a positional record
// parameter included) of a request input type (`RequestInputs`), whose type is a non-nullable value type, that is not
// `required` and has neither `[JsonRequired]` nor `[BindRequired]`; `[JsonIgnore]` and `[BindNever]` properties are
// not bound. Only properties declared in reportable trees are reported. Finding on the identifier; the detail names
// where the type is bound. The advice names `required` only where it compiles (C# 11 and .NET 7, or the attributes
// declared in source), and `[JsonRequired]` only where every target is .NET 7 or later (plan 36, D7).
internal static class RequiredValueInputPattern
{
    private const string Premise = "When a request leaves this value out, it silently becomes its default (`0`, `false`, the first enum member), and `[Required]` cannot tell.";

    private const string NullableAdvice = "Make it nullable and `[Required]`";

    private const string RequiredAdvice = ", mark it `required`";

    private const string JsonRequiredAdvice = "`[JsonRequired]` (JSON body) or ";

    private const string BindRequiredAdvice = "`[BindRequired]` (query, form, route).";

    // .NET 7 (plan 40).
    private const string JsonRequiredApi = "T:System.Text.Json.Serialization.JsonRequiredAttribute";

    private static readonly HashSet<string> Exempting = new(StringComparer.Ordinal)
    {
        "System.Text.Json.Serialization.JsonRequiredAttribute", "Microsoft.AspNetCore.Mvc.ModelBinding.BindRequiredAttribute",
        "System.Text.Json.Serialization.JsonIgnoreAttribute", "Microsoft.AspNetCore.Mvc.ModelBinding.BindNeverAttribute",
    };

    public static void Apply(CompilationContext ctx, string id)
    {
        var message = Message(ctx, id);
        var reported = new HashSet<IPropertySymbol>(SymbolEqualityComparer.Default);
        foreach (var (type, site) in RequestInputs.Of(ctx.Compilation, ctx.SourceTrees))
        {
            foreach (var property in RequestInputs.Properties(type).Where(IsSilentlyDefaulted))
            {
                if (Identifier(property) is { } identifier && ctx.Includes(identifier.SyntaxTree!) && reported.Add(property))
                {
                    ctx.ReportCustom(id, CompilationContext.PathOf(identifier.SyntaxTree!), identifier.GetLocation(), $"{message} It is bound by {site}.");
                }
            }
        }
    }

    // The json message where both `required` and `[JsonRequired]` compile; else the same sentence without them.
    private static string Message(CompilationContext ctx, string id)
    {
        var required = CSharpFeatures.Allow(ctx, CSharpFeatures.RequiredMembers);
        var jsonRequired = TargetFrameworks.Allow(ctx.Project.TargetFrameworks, JsonRequiredApi);
        if (required && jsonRequired)
        {
            return ctx.Message(id);
        }

        return $"{Premise} {NullableAdvice}{(required ? RequiredAdvice : string.Empty)}, or add {(jsonRequired ? JsonRequiredAdvice : string.Empty)}{BindRequiredAdvice}";
    }

    private static bool IsSilentlyDefaulted(IPropertySymbol property) =>
        property is { SetMethod: not null, IsRequired: false, Type: { IsValueType: true } type }
        && type.OriginalDefinition.SpecialType != SpecialType.System_Nullable_T
        && !Attributes(property).Any(attribute => attribute.AttributeClass is { } attributeType && Exempting.Contains(Symbols.QualifiedName(attributeType)));

    // The property's attributes, and for a positional record property those written on its parameter.
    private static IEnumerable<AttributeData> Attributes(IPropertySymbol property)
    {
        var parameter = property.ContainingType.InstanceConstructors
            .SelectMany(constructor => constructor.Parameters)
            .FirstOrDefault(candidate => candidate.Name == property.Name && candidate.DeclaringSyntaxReferences.Any(reference => property.DeclaringSyntaxReferences.Any(own => own.Span == reference.Span)));
        return parameter is null ? property.GetAttributes() : property.GetAttributes().Concat(parameter.GetAttributes());
    }

    private static SyntaxToken? Identifier(IPropertySymbol property) =>
        property.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() switch
        {
            PropertyDeclarationSyntax declaration => declaration.Identifier,
            ParameterSyntax parameter => parameter.Identifier,
            _ => null,
        };
}
