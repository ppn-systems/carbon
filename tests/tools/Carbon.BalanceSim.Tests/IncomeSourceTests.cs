// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Application.Bounties;
using Carbon.Contracts.Adventures.Bounties;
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
        data.Wheel.Should().NotBeEmpty().And.OnlyContain(w => w.ExpectedValue > 0d && w.Stake > 0d);
        data.Wheel.Where(w => w.MinLevel >= LuckyWheelRewardModel.EnforcedStage)
            .Should().NotBeEmpty().And.OnlyContain(w => w.ExpectedValue <= w.Stake);
        data.Wheel[0].Stake.Should().BeLessThan(data.Wheel[^1].Stake, "the cap of a low stage holds the stake down");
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
    [InlineData(35, 100d, null)]
    [InlineData(35, 101d, "Critical")]
    [InlineData(20, 101d, "Warning")]
    public void Check_FlagsAWheelWorthMoreThanItsStake_CriticalFromStage35(int minLevel, double value, string? severity)
    {
        List<Violation> violations = [];

        LuckyWheelRewardModel.Check([new LuckyWheelRow(minLevel, minLevel + 10, value, 100d)], violations);

        violations.Select(v => v.Severity.ToString()).Should().Equal(severity is null ? [] : [severity]);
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
