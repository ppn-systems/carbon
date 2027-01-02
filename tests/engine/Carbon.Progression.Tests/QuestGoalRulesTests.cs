// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Carbon.Items.Containers;
using Carbon.Progression.Quests;
using FluentAssertions;
using Xunit;

namespace Carbon.Progression.Tests;

public sealed class QuestGoalRulesTests
{
    private const uint Wanted = 7U;

    private static readonly QuestGoalKind[] s_kinds = [.. Enum.GetValues<QuestGoalKind>().Where(k => k != QuestGoalKind.None)];

    // The one deed each counted kind takes; the kinds that take none are not here.
    private static PlayerDeed? DeedOf(QuestGoalKind kind) => kind switch
    {
        QuestGoalKind.Kill or QuestGoalKind.Boss => PlayerDeed.Kill,
        QuestGoalKind.Craft => PlayerDeed.Craft,
        QuestGoalKind.Build => PlayerDeed.Build,
        QuestGoalKind.Reach => PlayerDeed.Reach,
        QuestGoalKind.Sleep => PlayerDeed.Sleep,
        QuestGoalKind.Fish => PlayerDeed.Fish,
        QuestGoalKind.Enhance => PlayerDeed.Enhance,
        QuestGoalKind.TowerFloor => PlayerDeed.TowerFloor,
        QuestGoalKind.RiftTier => PlayerDeed.RiftTier,
        QuestGoalKind.WorldBoss => PlayerDeed.WorldBoss,
        QuestGoalKind.Socket => PlayerDeed.Socket,
        QuestGoalKind.Harvest => PlayerDeed.Harvest,
        QuestGoalKind.Tame => PlayerDeed.Tame,
        QuestGoalKind.Outpost => PlayerDeed.Outpost,
        QuestGoalKind.Treasure => PlayerDeed.Treasure,
        QuestGoalKind.Bounty => PlayerDeed.Bounty,
        QuestGoalKind.SeaChest => PlayerDeed.SeaChest,
        QuestGoalKind.None or QuestGoalKind.Gather or QuestGoalKind.Talk or _ => null,
    };

    [Fact]
    public void Counts_EveryKindAgainstEveryDeed_TakesOnlyItsOwn()
    {
        foreach (QuestGoalKind kind in s_kinds)
        {
            foreach (PlayerDeed deed in Enum.GetValues<PlayerDeed>())
            {
                QuestGoalRules.Counts(kind, deed, Wanted, Wanted, targetIsBoss: false)
                    .Should().Be(DeedOf(kind) == deed, "{0} against {1}", kind, deed);
            }
        }
    }

    [Theory]
    [InlineData(QuestGoalKind.Kill)]
    [InlineData(QuestGoalKind.Boss)]
    [InlineData(QuestGoalKind.Craft)]
    [InlineData(QuestGoalKind.Build)]
    [InlineData(QuestGoalKind.Reach)]
    public void Counts_AnotherTarget_IsRefusedForAGoalThatNamesOne(QuestGoalKind kind) =>
        QuestGoalRules.Counts(kind, DeedOf(kind)!.Value, Wanted + 1U, Wanted, targetIsBoss: true).Should().BeFalse();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Counts_ABossGoalWithoutTarget_TakesAnyBossAndNothingElse(bool boss) =>
        QuestGoalRules.Counts(QuestGoalKind.Boss, PlayerDeed.Kill, 3U, wanted: 0U, targetIsBoss: boss).Should().Be(boss);

    [Theory]
    [InlineData(0U, 0U, true)]
    [InlineData(QuestGoalRules.InnBed, 0U, true)]
    [InlineData(0U, QuestGoalRules.InnBed, false)]
    [InlineData(QuestGoalRules.InnBed, QuestGoalRules.InnBed, true)]
    public void Counts_ASleep_TakesOnlyAnInnBedWhereTheGoalAsksForOne(uint bed, uint wanted, bool counts) =>
        QuestGoalRules.Counts(QuestGoalKind.Sleep, PlayerDeed.Sleep, bed, wanted, targetIsBoss: false).Should().Be(counts);

    [Fact]
    public void SourceOf_EveryKind_IsCoveredAndAgreesWithTheDeeds()
    {
        foreach (QuestGoalKind kind in s_kinds)
        {
            QuestGoalSource source = QuestGoalRules.SourceOf(kind);
            (source == QuestGoalSource.Deeds).Should().Be(DeedOf(kind) is not null, "{0}", kind);
        }

        QuestGoalRules.SourceOf(QuestGoalKind.Gather).Should().Be(QuestGoalSource.Items);
        QuestGoalRules.SourceOf(QuestGoalKind.Talk).Should().Be(QuestGoalSource.HandIn);
    }

    [Fact]
    public void SourceOf_AKindNoRuleCovers_Throws()
    {
        Action source = () => QuestGoalRules.SourceOf((QuestGoalKind)200);

        source.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Theory]
    [InlineData(QuestGoalKind.Kill, 4L, 2, 6L, false)]
    [InlineData(QuestGoalKind.TowerFloor, 4L, 2, 2L, true)]
    [InlineData(QuestGoalKind.RiftTier, 1L, 5, 5L, true)]
    public void ProgressAfter_AddsUpUnlessTheGoalIsAHeight(QuestGoalKind kind, long before, int amount, long after, bool height)
    {
        QuestGoalRules.ProgressAfter(kind, before, amount).Should().Be(after);
        QuestGoalRules.IsHeight(kind).Should().Be(height);
        QuestGoalRules.HasStoredBest(kind).Should().Be(height);
    }

    [Theory]
    [InlineData(QuestGoalKind.Kill, 3, 2L, false, false)]
    [InlineData(QuestGoalKind.Kill, 3, 3L, false, true)]
    [InlineData(QuestGoalKind.Kill, 3, 2L, true, false)]
    [InlineData(QuestGoalKind.Talk, 1, 0L, false, false)]
    [InlineData(QuestGoalKind.Talk, 1, 0L, true, true)]
    public void IsMet_TalkByItsNpc_OthersByProgress(QuestGoalKind kind, int count, long progress, bool beside, bool met) =>
        QuestGoalRules.IsMet(new QuestDefinition { Kind = kind, Count = count }, progress, beside).Should().Be(met);

    [Fact]
    public void Held_SumsTheSlotsOfTheItem() =>
        QuestGoalRules.Held([new ItemSlot(5U, 3), new ItemSlot(6U, 4), default, new ItemSlot(5U, 2)], 5U).Should().Be(5L);
}
