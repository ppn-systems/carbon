// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Progression.Config;
using FluentAssertions;
using Xunit;

namespace Carbon.Progression.Tests;

public sealed class PowerRealmTests
{
    private static readonly ProgressionConfig s_config = ProgressionConfig.LoadShippedDefaults();

    [Theory]
    [InlineData(0UL, 1, "forsaken_stray")]
    [InlineData(9_999UL, 1, "forsaken_stray")]
    [InlineData(10_000UL, 2, "ash_initiate")]
    [InlineData(50_000UL, 3, "ironblood_wanderer")]
    [InlineData(250_000UL, 4, "blackbrand_warden")]
    [InlineData(1_500_000UL, 5, "bloodsworn_knight")]
    [InlineData(10_000_000UL, 6, "abysswalker")]
    [InlineData(50_000_000UL, 7, "runebound_inquisitor")]
    [InlineData(250_000_000UL, 8, "dreadlord_of_dusk")]
    [InlineData(1_010_000_036UL, 8, "dreadlord_of_dusk")]
    [InlineData(1_500_000_000UL, 9, "voidcrown_sovereign")]
    [InlineData(10_000_000_000UL, 10, "eclipsed_demigod")]
    [InlineData(50_000_000_000UL, 11, "harbinger_of_ruin")]
    [InlineData(200_000_000_000UL, 12, "abyssal_elder_god")]
    [InlineData(999_999_999_999UL, 12, "abyssal_elder_god")]
    public void Resolve_ReturnsExpectedDarkFantasyRealm(ulong power, byte expectedTier, string expectedCode)
    {
        PowerRealmTierConfig realm = s_config.PowerRealms.Resolve(power);
        realm.Tier.Should().Be(expectedTier);
        realm.Code.Should().Be(expectedCode);
    }

    [Fact]
    public void CrossedRealm_DetectsBreakthroughOnlyWhenEnteringHigherTier()
    {
        s_config.PowerRealms.CrossedRealm(5_000UL, 9_999UL, out _).Should().BeFalse();
        s_config.PowerRealms.CrossedRealm(9_999UL, 10_000UL, out PowerRealmTierConfig entered).Should().BeTrue();
        entered.Tier.Should().Be(2);
        entered.Code.Should().Be("ash_initiate");

        s_config.PowerRealms.CrossedRealm(200_000_000_000UL, 500_000_000_000UL, out _).Should().BeFalse();
        s_config.PowerRealms.ResolveNext(200_000_000_000UL).Should().BeNull();
    }
}
