// Copyright (c) qlcheck contributors.
using System.Globalization;
using System.Numerics;
using Microsoft.CodeAnalysis;

namespace Qlcheck.Languages.CSharp.Catalog.Queries;

// `[Flags]` enums and their bits (plan 23): the flags-* rows and no-bitwise-non-flags.
internal static class FlagsEnums
{
    private const string FlagsAttribute = "System.FlagsAttribute";

    // An enum carrying System.FlagsAttribute, by symbol.
    public static bool IsFlags(INamedTypeSymbol? type) =>
        type is { TypeKind: TypeKind.Enum }
        && type.GetAttributes().Any(attribute => attribute.AttributeClass is { } attributeType && Symbols.QualifiedName(attributeType) == FlagsAttribute);

    // The member's value as bits, masked to the underlying type's size, so `-1` on an `int` enum is 0xFFFFFFFF.
    public static ulong Bits(IFieldSymbol member) =>
        member.ConstantValue switch
        {
            null => 0,
            ulong value => value,
            var value when IsUnsigned(value) => Convert.ToUInt64(value, CultureInfo.InvariantCulture) & AllBits(member.ContainingType),
            var value => unchecked((ulong)Convert.ToInt64(value, CultureInfo.InvariantCulture)) & AllBits(member.ContainingType),
        };

    // The OR of every single-bit member's value.
    public static ulong Defined(INamedTypeSymbol type) =>
        type.GetMembers()
            .OfType<IFieldSymbol>()
            .Select(Bits)
            .Where(bits => BitOperations.PopCount(bits) == 1)
            .Aggregate(0UL, (all, bit) => all | bit);

    private static bool IsUnsigned(object value) => value is byte or ushort or uint;

    // Every bit of the enum's underlying type: the value of `~0`, `-1` or `uint.MaxValue`.
    public static ulong AllBits(INamedTypeSymbol type) =>
        type.EnumUnderlyingType?.SpecialType switch
        {
            SpecialType.System_Byte or SpecialType.System_SByte => byte.MaxValue,
            SpecialType.System_UInt16 or SpecialType.System_Int16 => ushort.MaxValue,
            SpecialType.System_UInt32 or SpecialType.System_Int32 => uint.MaxValue,
            _ => ulong.MaxValue,
        };
}
