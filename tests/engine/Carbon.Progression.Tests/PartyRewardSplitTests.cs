// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Progression.Config;
using Carbon.Progression.Rewards;
using FluentAssertions;
using Xunit;

namespace Carbon.Progression.Tests;

/// <summary>ADR-101 D4: the split, its bonus and the ten-level cap.</summary>
public sealed class PartyRewardSplitTests
{
    private readonly ProgressionConfig _config = ProgressionConfig.LoadShippedDefaults();

    [Fact]
    public void ShareUnits_SumsToThePoolTimesTheBonus_ForEveryPartySize()
    {
        for (int members = 1; members <= PartyRewardSplit.MaxMembers; members++)
        {
            for (ulong pool = 1UL; pool <= 200UL; pool++)
            {
                (PartyRewardSplit.ShareUnits(pool, members) * (ulong)members)
                    .Should().Be(pool * PartyRewardSplit.UnitsPerPoint * (ulong)(9 + members) / 10UL);
            }
        }
    }

    [Fact]
    public void Pay_ManySmallHits_NeverExceedsTheShareAndLosesUnderOnePoint()
    {
        double carry = 0d;
        ulong paid = 0UL;
        for (int i = 0; i < 1_000; i++)
        {
            paid += PartyRewardSplit.Pay(_config.KillReward, PartyRewardSplit.ShareUnits(1UL, 3), 1, 1, ref carry);
        }

        paid.Should().Be(400UL);
    }

    [Fact]
    public void Pay_MonsterFarAbove_CountsAsTenLevelsAbove()
    {
        ulong units = PartyRewardSplit.ShareUnits(10_000UL, 2);
        double far = 0d;
        double capped = 0d;

        PartyRewardSplit.Pay(_config.KillReward, units, 500, 3, ref far).Should().Be(PartyRewardSplit.Pay(_config.KillReward, units, 13, 3, ref capped));
    }
}
