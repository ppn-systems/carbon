// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Abstractions.World.Travel;
using Carbon.Contracts.Maps.Travel;
using Carbon.Items.Containers;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>The wait after a journey by waystone or scroll, and the fight that forbids one (ADR-187 D3, D4).</summary>
public sealed class JourneyWearinessTests
{
    private const string Weary = "travel_weary";

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task StoneThenScroll_WithinTheWait_IsRefusedWithTheTimeLeft(bool signedOut, bool died)
    {
        JourneyWorlds worlds = await JourneyWorlds.StartAsync().ConfigureAwait(true);
        (int X, int Y) stone = worlds.RaiseWaystone(40, 0);
        await worlds.WaystoneUpAsync(stone).ConfigureAwait(true);
        await worlds.BalloonDownAsync().ConfigureAwait(true);
        if (died)
        {
            WorldProbe.Kill(worlds.World, worlds.Hero);
            worlds.Hero.IsDead = false;
        }

        if (signedOut)
        {
            worlds.SignOutAndIn();
        }

        worlds.World.StatusRules.HasActiveKey(worlds.Hero.Entity, Weary).Should().BeTrue();
        worlds.Sink.Journeys.Clear();

        worlds.ReadScroll();

        worlds.World.WorldId.Should().Be("overworld");
        worlds.Hero.Inventory.CountItem(JourneyWorlds.RecallScroll).Should().Be(1);
        (ulong _, JourneyPhase phase, JourneyKind kind, JourneyStop reason, uint left) =
            worlds.Sink.Journeys.Should().ContainSingle().Subject;
        (phase, kind, reason).Should().Be((JourneyPhase.Refused, JourneyKind.Recall, JourneyStop.Weary));
        left.Should().BeInRange(120_000U, 180_000U);
    }

    [Fact]
    public async Task TheBalloon_NeitherGivesNorAsks()
    {
        JourneyWorlds worlds = await JourneyWorlds.StartAsync().ConfigureAwait(true);

        await worlds.BalloonUpAsync().ConfigureAwait(true);
        await worlds.BalloonDownAsync().ConfigureAwait(true);

        worlds.World.StatusRules.HasActiveKey(worlds.Hero.Entity, Weary).Should().BeFalse();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task InAFight_NoJourneyByHandBegins(bool balloon)
    {
        JourneyWorlds worlds = await JourneyWorlds.StartAsync().ConfigureAwait(true);
        (int x, int y) = OverworldBalloon.WalkTo(worlds.World, JourneyWorlds.Conn);
        worlds.Directory.StepFixedTick();
        worlds.Hero.LastCombatDamageTick = worlds.World.CurrentTick;
        worlds.Sink.Journeys.Clear();

        if (balloon)
        {
            WorldTransferOutcome outcome = await worlds.Directory.SubmitPortalInteractAsync(JourneyWorlds.Conn, "skyhaven", x, y)
                .ConfigureAwait(true);
            outcome.Told.Should().BeTrue();
            worlds.Directory.StepFixedTick();
        }
        else
        {
            worlds.Hero.Inventory.SetSlot(0, new ItemSlot(JourneyWorlds.RecallScroll, 1));
            worlds.Directory.EnqueueAttackInput(JourneyWorlds.Conn, 0UL, default, 0);
            for (int tick = 0; tick < TestWorld.TickRate; tick++)
            {
                worlds.Directory.StepFixedTick();
            }
        }

        worlds.Hero.Journey.Should().BeNull();
        worlds.Sink.Journeys.Should().ContainSingle().Which.Reason.Should().Be(JourneyStop.InCombat);
    }
}
