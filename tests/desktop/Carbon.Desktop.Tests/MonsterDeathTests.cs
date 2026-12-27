// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Networking.Replication;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The length and the moments of a death by rank, and what the dying buffer keeps (prompt 185).</summary>
public sealed class MonsterDeathTests
{
    [Theory]
    [InlineData(MonsterRank.Normal, 0.9f)]
    [InlineData(MonsterRank.Veteran, 0.9f)]
    [InlineData(MonsterRank.Elite, 1.2f)]
    [InlineData(MonsterRank.Champion, 1.2f)]
    [InlineData(MonsterRank.Mythic, 1.2f)]
    [InlineData(MonsterRank.Boss, 2.6f)]
    public void For_Rank_TakesItsOwnLength(MonsterRank rank, float seconds)
    {
        MonsterDeathTimeline.For(rank, low: false).EndSeconds.Should().Be(seconds);
        DyingMonsterView.DurationFor(rank).Should().Be(seconds);
    }

    [Theory]
    [InlineData(MonsterRank.Normal, 0.55f)]
    [InlineData(MonsterRank.Boss, 1.4f)]
    public void For_LowQuality_IsShortAndBreaksNothing(MonsterRank rank, float seconds)
    {
        MonsterDeathTimeline low = MonsterDeathTimeline.For(rank, low: true);

        low.EndSeconds.Should().Be(seconds);
        low.Breaks.Should().BeFalse();
    }

    [Theory]
    [InlineData(MonsterDeathStyle.Collapse)]
    [InlineData(MonsterDeathStyle.Splat)]
    [InlineData(MonsterDeathStyle.Topple)]
    public void Sample_Ordinary_IsOpaqueUntilItLeaves(MonsterDeathStyle style)
    {
        MonsterDeathTimeline timeline = MonsterDeathTimeline.For(MonsterRank.Normal, low: false);
        foreach (float t in new[] { 0f, 0.05f, 0.14f, 0.23f, 0.33f, 0.7f })
        {
            MonsterDeathPose.Sample(t, style, in timeline, reduceMotion: false).Opacity.Should().Be(1f, "at {0}", t);
        }
    }

    [Fact]
    public void Sample_Boss_TremblesWhileItStaggersAndKeepsItsLightAsItLies()
    {
        MonsterDeathTimeline timeline = MonsterDeathTimeline.For(MonsterRank.Boss, low: false);

        MonsterDeathPose.Sample(0.11f, MonsterDeathStyle.Topple, in timeline, false).HitFlash.Should().Be(1f);
        MonsterDeathPose.Sample(0.42f, MonsterDeathStyle.Topple, in timeline, false).Tremble.Should().NotBe(0);
        MonsterDeathPose.Sample(0.89f, MonsterDeathStyle.Topple, in timeline, false).TiltRadians.Should().Be(0f);
        MonsterDeathPose.Sample(1.25f, MonsterDeathStyle.Topple, in timeline, false).TiltRadians.Should().BeApproximately(MonsterDeathPose.ToppleRadians, 0.001f);
        MonsterDeathPose.Sample(1.5f, MonsterDeathStyle.Topple, in timeline, false).Light.Should().BeApproximately(0.5f, 0.01f);
        MonsterDeathPose.Sample(1.99f, MonsterDeathStyle.Topple, in timeline, false).Opacity.Should().Be(1f);
    }

    [Fact]
    public void Sample_Ordinary_IsMovedAlongTheBlowFallsAndSpringsOnce()
    {
        MonsterDeathTimeline timeline = MonsterDeathTimeline.For(MonsterRank.Normal, low: false);

        MonsterDeathPose.Sample(0f, MonsterDeathStyle.Collapse, in timeline, false).Push.Should().Be(3f);
        MonsterDeathPose.Sample(0.2299f, MonsterDeathStyle.Collapse, in timeline, false).Lift.Should().Be(0f);
        MonsterDeathPose.Sample(0.28f, MonsterDeathStyle.Collapse, in timeline, false).Lift.Should().BeApproximately(1.5f, 0.01f);
        MonsterDeathPose.Sample(0.33f, MonsterDeathStyle.Collapse, in timeline, false).Lift.Should().Be(0f);
    }

    [Fact]
    public void Sample_ReduceMotion_StaysAsStruckAndFadesAtTheEnd()
    {
        MonsterDeathTimeline timeline = MonsterDeathTimeline.For(MonsterRank.Normal, low: false);
        foreach (float t in new[] { 0.01f, 0.23f, 0.28f, 0.7f })
        {
            MonsterDeathFrame frame = MonsterDeathPose.Sample(t, MonsterDeathStyle.Topple, in timeline, reduceMotion: true);
            (frame.Scale, frame.TiltRadians, frame.Push, frame.Lift, frame.Opacity).Should().Be((Vector2.One, 0f, 0f, 0f, 1f));
        }

        MonsterDeathPose.Sample(0.85f, MonsterDeathStyle.Topple, in timeline, reduceMotion: true).Opacity.Should().BeLessThan(1f);
    }

    [Fact]
    public void Buffer_EveryEntry_StaysForItsDeathAndTheLongestWait()
    {
        DyingMonsterBuffer buffer = new();
        buffer.Add(Monster(1UL, MonsterRank.Normal));
        buffer.Add(Monster(2UL, MonsterRank.Boss));
        DyingMonsterView[] dying = new DyingMonsterView[DyingMonsterBuffer.Capacity];

        buffer.Advance(1.04f);
        buffer.CopyTo(dying).Should().Be(2);
        buffer.Advance(0.02f);
        buffer.CopyTo(dying).Should().Be(1);
        buffer.Advance(1.68f);
        buffer.CopyTo(dying).Should().Be(1, "a boss takes 2.6 s and may wait 0.15 s");
        buffer.Advance(0.02f);
        buffer.CopyTo(dying).Should().Be(0);
    }

    [Fact]
    public void Buffer_Full_DropsTheOldestOfTheLowestRank()
    {
        DyingMonsterBuffer buffer = new();
        buffer.Add(Monster(1UL, MonsterRank.Boss));
        for (ulong id = 2UL; id <= DyingMonsterBuffer.Capacity + 1UL; id++)
        {
            buffer.Add(Monster(id, MonsterRank.Normal));
        }

        DyingMonsterView[] dying = new DyingMonsterView[DyingMonsterBuffer.Capacity];
        buffer.CopyTo(dying).Should().Be(DyingMonsterBuffer.Capacity);
        dying.Should().Contain(entry => entry.Entity.NetworkId == 1UL, "the boss outlasts the crowd");
        dying.Should().NotContain(entry => entry.Entity.NetworkId == 2UL);
    }

    private static RemoteEntityView Monster(ulong id, MonsterRank rank) =>
        new(id, EntityKind.Monster, "m", Vector2.Zero, Vector2.Zero, 8f, 0f, 10f, Rank: rank);

    [Fact]
    public void ThirtyTwoBodiesBreakingAtOnce_DrawNoMoreThanTheFramesBudgetAndAllocateNothing()
    {
        using HeadlessGeometry geometry = new(1.5f);
        DeathCellPainter cells = new();
        MonsterDeathTimeline timeline = MonsterDeathTimeline.For(MonsterRank.Normal, low: false);

        void Frame()
        {
            geometry.Clear();
            cells.BeginFrame();
            for (ulong id = 0; id < 32UL; id++)
            {
                cells.Draw(geometry.Batch, in timeline, timeline.FadeSeconds + 0.1f, Vector2.Zero, 9f, 34f, water: false, ImpactMaterial.Flesh, id);
            }
        }

        // A frame's squares are flushed by the next one's Clear. The first two flushes of a process run BlendState's
        // equality for the first time, which allocates once each (prompt 269): the warm-up is far past them.
        AllocationResult window = AllocationProbe.Measure(600, warmupIterations: 600, _ => Frame());

        window.Bytes.Should().Be(0L, window.ToString());

        geometry.VertexCount.Should().Be(DeathCellPainter.FrameBudget * 4);
        DeathCellPainter.FrameBudget.Should().Be(160);
    }

}
