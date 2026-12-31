// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.Feedback.NumbersAndImpacts;
using Carbon.Graphics.Batching.Common;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Floating combat numbers (prompt 148): hits add up, the ring is bounded, and each kind moves its own way.</summary>
public sealed class CombatTextTests
{
    private const float Dt = 1f / 60f;
    private static readonly ColorRgba s_white = new(255, 255, 255, 255);

    [Fact]
    public void Add_QuickHitsOfOneKindOnOneTarget_ShowTheirSumAndPopAgain()
    {
        CombatTextFeed feed = new();
        feed.Add(Hit(7.2f, target: 5UL), s_white);
        feed.Update(0.1f);
        feed.Add(Hit(4.2f, target: 5UL), s_white);

        Alive(feed).Should().Be(1);
        FloatingCombatText text = Newest(feed);
        text.Text.Should().Be("-12", "the sum of 7.2 and 4.2, rounded up once");
        text.Age.Should().Be(0f, "the number pops again");
    }

    [Theory]
    [InlineData(6UL, false, false, 0.05f)]
    [InlineData(5UL, true, false, 0.05f)]
    [InlineData(5UL, false, true, 0.05f)]
    [InlineData(5UL, false, false, 0.13f)]
    [InlineData(0UL, false, false, 0.05f)]
    public void Add_AnotherTargetKindOrALaterHit_ShowsItsOwnNumber(ulong target, bool critical, bool victim, float wait)
    {
        CombatTextFeed feed = new();
        feed.Add(Hit(7f, target: target == 0UL ? 0UL : 5UL), s_white);
        feed.Update(wait);
        feed.Add(Hit(4f, target, critical, victim), s_white);

        Alive(feed).Should().Be(2);
        Newest(feed).Text.Should().StartWith("-4");
    }

    [Fact]
    public void Add_MoreThanTheRingHolds_KeepsTheNewest()
    {
        CombatTextFeed feed = new();
        for (int i = 1; i <= CombatTextFeed.Capacity + 3; i++)
        {
            feed.Add(Hit(i, target: 0UL), s_white);
        }

        Alive(feed).Should().Be(CombatTextFeed.Capacity).And.Be(48);
        feed.FromOldest(0).Text.Should().Be("-4");
        Newest(feed).Text.Should().Be("-51");
    }

    [Fact]
    public void Update_PastTheLife_RemovesTheText()
    {
        CombatTextFeed feed = new();
        feed.Add(Hit(3f, target: 1UL), s_white);
        feed.Update(CombatTextFeed.LifeSeconds);

        Alive(feed).Should().Be(0);
    }

    [Fact]
    public void Frame_With48Numbers_AllocatesNothing()
    {
        CombatTextFeed feed = new();
        for (int i = 0; i < CombatTextFeed.Capacity; i++)
        {
            feed.Add(Hit(i, target: (ulong)i + 1UL, critical: i % 2 == 0), s_white);
        }

        AllocationResult window = AllocationProbe.Measure(600, warmupIterations: 600, frame =>
        {
            feed.Update(Dt * 0.01f);
            for (int i = 0; i < CombatTextFeed.Capacity; i++)
            {
                ref readonly FloatingCombatText text = ref feed.FromOldest(i);
                _ = CombatTextMotion.Offset(text.Kind, text.Age, text.Side, reduceMotion: false);
                _ = CombatTextMotion.Scale(text.Age, reduceMotion: false) * CombatTextMotion.Alpha(text.Age);
            }
        });

        window.Bytes.Should().Be(0, window.ToString());
    }

    [Fact]
    public void Motion_DealtNumber_PopsThenArcsToItsSide()
    {
        CombatTextMotion.Pop(0f).Should().BeApproximately(1.7f, 1e-3f);
        CombatTextMotion.Pop(0.09f).Should().BeApproximately(0.95f, 1e-3f);
        CombatTextMotion.Pop(0.16f).Should().BeApproximately(1f, 1e-3f);
        Vector2 early = CombatTextMotion.Offset(CombatTextKind.Dealt, 0.4f, -1f, reduceMotion: false);
        early.X.Should().BeApproximately(-12f, 1e-3f);
        early.Y.Should().BeLessThan(-14f, "it rises first");
        CombatTextMotion.Offset(CombatTextKind.Dealt, 0.9f, -1f, reduceMotion: false).Y.Should().BeGreaterThan(early.Y, "then gravity brings it back");
        CombatTextMotion.Offset(CombatTextKind.Taken, 0.4f, 1f, reduceMotion: false).Y.Should().BePositive("damage taken falls");
        CombatTextMotion.Offset(CombatTextKind.Crit, 0.18f, 1f, reduceMotion: false).Should().Be(Vector2.Zero, "a critical hit stands still first");
        CombatTextMotion.Offset(CombatTextKind.Heal, 0.4f, 1f, reduceMotion: false).X.Should().Be(0f, "a heal goes straight up");
    }

    [Fact]
    public void StarRadius_Still_IsFullAtOnce_OtherwiseGrows()
    {
        float full = CombatTextMotion.StarRadius(CombatTextMotion.StarGrowSeconds, still: false);

        CombatTextMotion.StarRadius(0f, still: true).Should().Be(full);
        CombatTextMotion.StarRadius(0f, still: false).Should().BeLessThan(full);
    }

    [Theory]
    [InlineData((byte)CombatTextKind.Dealt)]
    [InlineData((byte)CombatTextKind.Taken)]
    [InlineData((byte)CombatTextKind.Crit)]
    public void Motion_ReduceMotion_IsAPlainRiseWithoutPop(byte kindValue)
    {
        CombatTextKind kind = (CombatTextKind)kindValue;
        CombatTextMotion.Scale(0f, reduceMotion: true).Should().Be(CombatTextMotion.Scale(10f, reduceMotion: false), "the settled size from the start");
        Vector2 offset = CombatTextMotion.Offset(kind, 0.5f, 1f, reduceMotion: true);
        offset.X.Should().Be(0f);
        offset.Y.Should().BeNegative();
    }

    [Fact]
    public void Alpha_IsFullUntilTheLastQuarterSecond()
    {
        CombatTextMotion.Alpha(CombatTextFeed.LifeSeconds - 0.25f).Should().BeApproximately(1f, 1e-4f);
        CombatTextMotion.Alpha(CombatTextFeed.LifeSeconds - 0.125f).Should().BeApproximately(0.5f, 1e-4f);
    }

    [Theory]
    [InlineData(false, false, false, 0f)]
    [InlineData(true, false, false, ImpactPresenter.StrongPush)]
    [InlineData(true, true, false, ImpactPresenter.KillPush)]
    [InlineData(false, true, false, ImpactPresenter.KillPush)]
    [InlineData(true, true, true, 0f)]
    public void CameraPush_OnlyForCritsAndKills_AlongTheSwing(bool critical, bool killed, bool reduceMotion, float units)
    {
        ImpactPresenter presenter = new();
        ImpactFeelOptions options = new(ReduceMotion: reduceMotion, ScreenShake: true);
        StrikeImpactEvent hit = new(1UL, 2UL, Vector2.Zero, 1f, 1000f, critical, killed, IsLocalAttacker: true, IsLocalVictim: false);
        presenter.Step(default, Vector2.UnitX, [hit], 0f, options);
        presenter.Step(default, Vector2.UnitX, [], TraumaShake.PushOutSeconds, options);

        // The shake itself stays under MaxOffset * trauma²; what is left along the swing is the push.
        float shake = presenter.Trauma * presenter.Trauma * TraumaShake.MaxOffset * 1.5f;
        presenter.CameraOffset(options).X.Should().BeApproximately(units, shake + 1e-3f);
    }

    private static CombatFeedbackEvent Hit(float amount, ulong target, bool critical = false, bool victim = false) =>
        new(Vector2.Zero, amount, critical, IsHeal: false, IsLocalVictim: victim, TargetNetworkId: target);

    private static int Alive(CombatTextFeed feed)
    {
        int count = 0;
        for (int i = 0; i < CombatTextFeed.Capacity; i++)
        {
            count += CombatTextFeed.IsAlive(in feed.FromOldest(i)) ? 1 : 0;
        }

        return count;
    }

    private static FloatingCombatText Newest(CombatTextFeed feed) => feed.FromOldest(CombatTextFeed.Capacity - 1);
}
