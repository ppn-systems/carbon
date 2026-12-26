// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Progression.Config;
using Carbon.Progression.Skills;
using FluentAssertions;
using Xunit;

namespace Carbon.Progression.Tests;

/// <summary>May this hero have the next rank of this skill (ADR-080).</summary>
public sealed class SkillRankRequirementTests
{
    private static readonly ProgressionConfig s_config = ProgressionConfig.LoadShippedDefaults();
    private static readonly SkillDefinition s_whirlwind = SkillCatalog.Skills.GetRequired(SkillCatalog.WhirlwindId);

    [Theory]
    [InlineData(0, 1_999UL, false, SkillRankVerdict.NeedsPower, 1)]
    [InlineData(0, 2_000UL, false, SkillRankVerdict.Met, 1)]
    [InlineData(0, 0UL, true, SkillRankVerdict.Met, 1)]
    [InlineData(6, 800_000_000UL, false, SkillRankVerdict.Met, 7)]
    [InlineData(7, ulong.MaxValue, false, SkillRankVerdict.HighestRank, 0)]
    [InlineData(7, 0UL, true, SkillRankVerdict.HighestRank, 0)]
    public void Check_ForTheNextRank_AsksItsPowerUnlessCreative(int rank, ulong power, bool creative, SkillRankVerdict verdict, int next)
    {
        SkillRankCheck check = SkillRankRequirement.Check(s_config.SkillTraining, s_whirlwind, (byte)rank, power, creative);

        check.Verdict.Should().Be(verdict);
        check.NextRank.Should().Be((byte)next);
    }

    [Fact]
    public void Check_OfAnOpenRank_SaysWhatEachWayToItAsks() =>
        SkillRankRequirement.Check(s_config.SkillTraining, s_whirlwind, 1, 50_000UL, creative: false).Should().Be(
            new SkillRankCheck(SkillRankVerdict.Met, 2, 50_000UL, 100_000UL, 10_800, 3));

    [Theory]
    [InlineData(0, SkillRankVerdict.NotListed)]
    [InlineData(7, SkillRankVerdict.HighestRank)]
    public void Check_WithoutATrainingTable_StillSaysTheHighestRank(int rank, SkillRankVerdict verdict)
    {
        SkillRankRequirement.Check(null, s_whirlwind, (byte)rank, ulong.MaxValue, creative: true).Verdict.Should().Be(verdict);
        SkillRankRequirement.Check(new SkillTrainingConfig(), s_whirlwind, (byte)rank, ulong.MaxValue, creative: true).Verdict.Should().Be(verdict);
    }
}
