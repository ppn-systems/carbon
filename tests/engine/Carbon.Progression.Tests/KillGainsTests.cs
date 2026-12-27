// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Sockets;
using Carbon.Progression.Rewards;
using FluentAssertions;
using Xunit;

namespace Carbon.Progression.Tests;

/// <summary>ADR-198: the gear raises what a kill pays, by its own percent, carrying the part of a point to the next one.</summary>
public sealed class KillGainsTests
{
    [Fact]
    public void SmallAmounts_LoseNothing_AndAreNeverRoundedUp()
    {
        KillGains gains = Gains(GemStat.PowerGainPercent, 3f);
        ulong paid = 0UL;
        for (int i = 0; i < 1000; i++)
        {
            paid += gains.Power(1UL);
        }

        paid.Should().Be(1030UL, "3% of a thousand single points is thirty, none of which a lone kill could show");
    }

    [Fact]
    public void EachGain_HasItsOwnPercentAndItsOwnCarry()
    {
        GemBonus bonus = default;
        bonus.Add(GemStat.PowerGainPercent, 10f);
        bonus.Add(GemStat.PotentialGainPercent, 25f);
        KillGains gains = default;
        gains.Follow(in bonus);

        gains.Power(100UL).Should().Be(110UL);
        gains.Potential(100UL).Should().Be(125UL);
        gains.Gold(100L).Should().Be(100L, "no pearl is set");
        gains.PowerPercent.Should().Be(10f);
        gains.PotentialPercent.Should().Be(25f);
        gains.IsEmpty.Should().BeFalse();
    }

    [Fact]
    public void AFullKit_IsNotCut_ByAnyCap()
    {
        KillGains gains = Gains(GemStat.GoldGainPercent, 850f);

        gains.Gold(1_000L).Should().Be(9_500L);
        gains.GoldPercent.Should().Be(850f);
    }

    [Fact]
    public void TheCarry_StaysWhenTheGearChanges_AndACopyLeavesTheOriginalAlone()
    {
        KillGains gains = Gains(GemStat.PowerGainPercent, 50f);
        gains.Power(1UL).Should().Be(1UL);

        KillGains tried = gains;
        tried.Power(1UL).Should().Be(2UL);
        gains.Follow(Bonus(GemStat.PowerGainPercent, 50f));

        gains.Power(1UL).Should().Be(2UL, "the half a point waiting is still there");
    }

    [Fact]
    public void WithoutGems_TheAmountIsUntouched()
    {
        KillGains gains = default;

        gains.Power(7UL).Should().Be(7UL);
        gains.Gold(-3L).Should().Be(-3L);
        gains.IsEmpty.Should().BeTrue();
    }

    private static GemBonus Bonus(GemStat stat, float percent)
    {
        GemBonus bonus = default;
        bonus.Add(stat, percent);
        return bonus;
    }

    private static KillGains Gains(GemStat stat, float percent)
    {
        KillGains gains = default;
        gains.Follow(Bonus(stat, percent));
        return gains;
    }
}
