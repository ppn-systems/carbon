// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Application.Bounties;
using Carbon.Contracts.Items;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.BalanceSim.Tests;

/// <summary>The income sources other than hunting and their limits.</summary>
public sealed class IncomeSourceTests
{
    private static readonly Lazy<BalanceContent> s_content = new(() => BalanceContent.LoadFromDirectory(RepositoryPaths.ConfigDirectory));

    [Fact]
    public void ShippedConfig_MeasuresEverySource_AndTheWheelStaysUnderItsStake()
    {
        BalanceReportData data = BalanceAnalysis.Analyze(s_content.Value, BalanceProfile.Fast);

        data.Income.Select(r => r.Source).Distinct().Should().BeEquivalentTo("quests", "treasure maps", "fishing", "bounties");
        data.Income.Should().OnlyContain(r => r.GoldPerHour > 0d && r.Hunting > 0d);
        data.Wheel.Should().NotBeNull();
        data.Wheel!.ExpectedValue.Should().BeInRange(1d, data.Wheel.Stake);
    }

    [Theory]
    [InlineData(150, true, false)]
    [InlineData(151, true, true)]
    [InlineData(900, false, false)]
    public void Check_FlagsOnlyARepeatableSourceAboveTheLimit(int goldPerHour, bool repeatable, bool flagged)
    {
        List<Violation> violations = [];

        IncomeSourceRow.Check([new IncomeSourceRow("source", 1, 7, goldPerHour, 100d, repeatable, string.Empty)], violations);

        violations.Should().HaveCount(flagged ? 1 : 0);
    }

    [Theory]
    [InlineData(100d, false)]
    [InlineData(101d, true)]
    public void Check_FlagsAWheelWorthMoreThanItsStake(double value, bool flagged)
    {
        List<Violation> violations = [];

        LuckyWheelRewardModel.Check(new LuckyWheelRow(value, 100d), violations);

        violations.Should().HaveCount(flagged ? 1 : 0);
    }

    [Fact]
    public void BountyPools_MirrorTheServerBoard()
    {
        BalanceContent content = s_content.Value;
        BountyBoardPolicy policy = BountyBoardPolicy.FromCatalogs(content.Creatures.Catalog, content.Economy.Items, content.Creatures.Spawning);

        foreach (BountyTier tier in Enum.GetValues<BountyTier>())
        {
            if (tier is < BountyTier.Wood or > BountyTier.Mythic)
            {
                continue;
            }

            BountyRewardModel.Pool(content, tier).Select(d => d.ArchetypeId).Should()
                .BeEquivalentTo(policy.GetTargetsForTier(tier), "tier {0}", tier);
        }
    }
}
