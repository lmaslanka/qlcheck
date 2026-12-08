using Microsoft.CodeAnalysis;
using Qlcheck.Languages.CSharp.Catalog.Queries;

namespace Qlcheck.Tests;

public sealed class FlagsEnumsTests
{
    [Theory]
    [InlineData("[Flags] enum E { None = 0 }", true)]
    [InlineData("[System.Flags] enum E { None = 0 }", true)]
    [InlineData("[FlagsAttribute] enum E { None = 0 }", true)]
    [InlineData("[My.Flags] enum E { None = 0 }", false)]
    [InlineData("enum E { None = 0 }", false)]
    public void IsFlags_reads_system_flags_attribute_by_symbol(string declaration, bool expected)
    {
        Assert.Equal(expected, FlagsEnums.IsFlags(Enum(declaration)));
    }

    [Theory]
    [InlineData("[Flags] enum E { All = -1 }", 0xFFFF_FFFFUL)]
    [InlineData("[Flags] enum E : long { All = -1 }", ulong.MaxValue)]
    [InlineData("[Flags] enum E : byte { All = 255 }", 0xFFUL)]
    [InlineData("[Flags] enum E : sbyte { All = -1 }", 0xFFUL)]
    [InlineData("[Flags] enum E : short { Top = -32768 }", 1UL << 15)]
    [InlineData("[Flags] enum E : ulong { Top = 1UL << 63 }", 1UL << 63)]
    public void Bits_masks_the_value_to_the_underlying_size(string declaration, ulong expected)
    {
        Assert.Equal(expected, FlagsEnums.Bits(Enum(declaration).GetMembers().OfType<IFieldSymbol>().Single()));
    }

    [Fact]
    public void Defined_is_the_or_of_single_bit_members()
    {
        var type = Enum("[Flags] enum E { None = 0, Read = 1, Write = 2, ReadWrite = 3, Exec = 8, All = -1 }");

        Assert.Equal(1UL | 2UL | 8UL, FlagsEnums.Defined(type));
    }

    private static INamedTypeSymbol Enum(string declaration)
    {
        var ctx = MatchFixtures.Context($$"""
            using System;

            namespace My
            {
                sealed class FlagsAttribute : Attribute { }
            }

            {{declaration}}
            """);
        return ctx.Model.Compilation.GetTypeByMetadataName("E")!;
    }
}
