// Copyright (c) qlcheck contributors.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// Whether a value can pass a runtime type check (plan 24b, safe-cast): a value whose static type is the source can be
// of the target type at run time. Judged as the runtime does it, not as the compiler converts: a boxed value type
// unboxes only to itself, its nullable form, or an enum with the same underlying type (an integral type to such an
// enum and back), and otherwise reaches only its base types and interfaces; a reference type follows the language's
// reference conversions, which allow exactly the checks that can succeed (user-defined conversions do not run on a
// boxed value). Null when the pair is not judged: `object`, `dynamic`, `ValueType`, `Enum`, an unconstrained type
// parameter, or an error type.
internal static class RuntimeConversions
{
    public static bool? CanBe(CSharpCompilation compilation, ITypeSymbol source, ITypeSymbol target)
    {
        var from = Symbols.WithoutNullable(source);
        var to = Symbols.WithoutNullable(target);
        if (IsOpen(from) && from is not ITypeParameterSymbol || IsOpen(to))
        {
            return null;
        }

        return from switch
        {
            ITypeParameterSymbol parameter => CanParameterBe(compilation, parameter, to),
            { IsValueType: true } => CanValueBe(compilation, from, to),
            _ => compilation.ClassifyConversion(from, to) is { Exists: true, IsUserDefined: false },
        };
    }

    // A type every value may be, or one that is not known well enough to judge.
    private static bool IsOpen(ITypeSymbol type) =>
        type.SpecialType is SpecialType.System_Object or SpecialType.System_ValueType or SpecialType.System_Enum
        || type.TypeKind is TypeKind.Dynamic or TypeKind.Error or TypeKind.TypeParameter;

    private static bool CanValueBe(CSharpCompilation compilation, ITypeSymbol value, ITypeSymbol target)
    {
        if (SymbolEqualityComparer.Default.Equals(value, target))
        {
            return true;
        }

        if (target.IsValueType)
        {
            return (value.TypeKind == TypeKind.Enum || target.TypeKind == TypeKind.Enum)
                && SymbolEqualityComparer.Default.Equals(Underlying(value), Underlying(target));
        }

        return compilation.ClassifyConversion(value, target).IsBoxing;
    }

    // A `struct` constraint allows any value type; a class constraint acts as that class. Anything else is open.
    private static bool? CanParameterBe(CSharpCompilation compilation, ITypeParameterSymbol parameter, ITypeSymbol target)
    {
        if (parameter.ConstraintTypes.FirstOrDefault(type => type.TypeKind == TypeKind.Class) is { } bound)
        {
            return CanBe(compilation, bound, target);
        }

        if (parameter.HasValueTypeConstraint)
        {
            return target.IsValueType || target.TypeKind == TypeKind.Interface;
        }

        return null;
    }

    private static ITypeSymbol Underlying(ITypeSymbol type) =>
        type is INamedTypeSymbol { EnumUnderlyingType: { } underlying } ? underlying : type;
}
