// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Landmarks.Outposts;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>Held, leaderless and freed, and who stands there (ADR-205 D4, D5, D8).</summary>
public sealed class OutpostStateTests
{
    private const float Near = 10f;
    private const float Unseen = 36f;
    private const float Far = 80f;
    private const ulong Refill = 100UL;

    private static readonly OutpostTiming s_timing = new(RaiseTiles: 40f, ViewTiles: 30f, LeaveTiles: 56f, Refill);

    [Fact]
    public void Step_WithEveryPlayerGoneAndBack_WithdrawsAndRaisesTheSameGarrison()
    {
        OutpostState state = new(in s_timing, guards: 5);

        state.Step(1UL, Near).Should().Be(OutpostMove.Raise);
        state.Step(2UL, Far).Should().Be(OutpostMove.Withdraw);
        state.Step(3UL, Near).Should().Be(OutpostMove.Raise);
        state.GuardsLeft.Should().Be(5);
    }

    [Fact]
    public void TryFree_WhileTheLeaderLives_ChangesNothing()
    {
        OutpostState state = new(in s_timing, guards: 5);
        state.GuardFell(1UL);

        state.TryFree().Should().BeFalse();
        state.Status.Should().Be(OutpostStatus.Held);
    }

    [Fact]
    public void TryFree_AfterTheLeaderFell_FreesForGood()
    {
        OutpostState state = new(in s_timing, guards: 5);
        state.LeaderFell(1UL);

        state.TryFree().Should().BeTrue();

        state.Status.Should().Be(OutpostStatus.Freed);
        state.Step(Refill * 10, Near).Should().Be(OutpostMove.None);
    }

    [Fact]
    public void Step_AfterLosses_RefillsOnlyInTimeAndOutOfView()
    {
        OutpostState state = new(in s_timing, guards: 5);
        state.GuardFell(1UL);
        state.LeaderFell(1UL);

        _ = state.Step(Refill, Far);
        state.GuardsLeft.Should().Be(4, "the time is not up");
        _ = state.Step(Refill + 2, Far);
        state.GuardsLeft.Should().Be(5);
        state.Status.Should().Be(OutpostStatus.Held);
    }

    [Fact]
    public void Step_WithAPlayerInView_DoesNotRefill()
    {
        OutpostState state = new(in s_timing, guards: 5);
        state.GuardFell(1UL);

        _ = state.Step(Refill * 10, Near);

        state.GuardsLeft.Should().Be(4);
    }

    [Fact]
    public void Step_ForAGarrisonKilledToTheLast_ReturnsWhilePlayersStayOutOfView()
    {
        OutpostState state = new(in s_timing, guards: 1);
        _ = state.Step(1UL, Near);
        state.GuardFell(2UL);
        state.LeaderFell(2UL);

        state.Step(3UL, Unseen).Should().Be(OutpostMove.None);
        state.Step(Refill + 3, Unseen).Should().Be(OutpostMove.Raise);
        state.Status.Should().Be(OutpostStatus.Held);
    }
}
