// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Carbon.Items.Enchanting;
using FluentAssertions;
using Xunit;

namespace Carbon.Items.Tests;

public sealed class BaneFamilyTests
{
    [Theory]
    [InlineData(EnchantEffect.BeastBanePercent, "beast")]
    [InlineData(EnchantEffect.UndeadBanePercent, "undead")]
    [InlineData(EnchantEffect.ElementalBanePercent, "elemental")]
    public void GetBaneFamily_OfABane_NamesItsFamily(EnchantEffect effect, string family) =>
        EnchantmentCatalog.GetBaneFamily(effect).Should().Be(family);

    [Fact]
    public void GetBaneFamily_OfEveryOtherEffect_IsNone() =>
        Enum.GetValues<EnchantEffect>().Count(effect => EnchantmentCatalog.GetBaneFamily(effect) is not null).Should().Be(3);
}
