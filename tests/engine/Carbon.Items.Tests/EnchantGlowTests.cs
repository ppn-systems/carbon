// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Containers;
using Carbon.Items.Enchanting;
using FluentAssertions;
using Xunit;

namespace Carbon.Items.Tests;

/// <summary>ADR-054: the enchant glow packed into the replicated <c>WeaponEnchantLines</c> byte, and its compatibility with ADR-052 counts.</summary>
public sealed class EnchantGlowTests
{
    [Theory]
    [InlineData((byte)1)]
    [InlineData((byte)2)]
    [InlineData((byte)3)]
    [InlineData((byte)4)]
    public void Unpack_Adr052BareLineCount_KeepsTheCountAsAMixedAura(byte count) =>
        EnchantGlow.Unpack(count).Should().Be(new EnchantGlow(count, EnchantAuraKind.Mixed), "an old count still means enchanted, with that many lines");

    [Fact]
    public void Unpack_ZeroOrOutOfRange_ReadsSafely()
    {
        EnchantGlow.Unpack(0).Should().Be(EnchantGlow.None);
        EnchantGlow.Unpack(0x70).Should().Be(EnchantGlow.None, "no lines means no aura, whatever the kind bits say");
        EnchantGlow.Unpack(0x07).Lines.Should().Be(ItemEnchantments.MaxLines, "a count above the cap clamps");
        EnchantGlow.Unpack(0x71).Kind.Should().Be(EnchantAuraKind.Mixed, "an unknown kind reads as mixed");
    }

    [Theory]
    [InlineData(EnchantAuraKind.Offense, (byte)0x14)]
    [InlineData(EnchantAuraKind.Defense, (byte)0x24)]
    [InlineData(EnchantAuraKind.Utility, (byte)0x34)]
    [InlineData(EnchantAuraKind.Mixed, (byte)0x44)]
    public void Pack_FourLines_PutsTheKindInBitsFourToSix(EnchantAuraKind kind, byte expected)
    {
        EnchantGlow glow = new(4, kind);

        glow.Pack().Should().Be(expected);
        EnchantGlow.Unpack(expected).Should().Be(glow);
        ((byte)(expected & 0x88)).Should().Be(0, "bits 3 and 7 stay clear");
    }
}
