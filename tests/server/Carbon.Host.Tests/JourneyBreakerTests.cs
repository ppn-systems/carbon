// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Travel;
using Carbon.Application.World;
using Carbon.Application.World.Duels;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Maps.Travel;
using Carbon.Items.Containers;
using Carbon.Simulation.ECS.Components;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>What breaks a journey being prepared (ADR-187 D2): nothing is paid and nobody goes anywhere.</summary>
public sealed class JourneyBreakerTests
{
    private const uint Horse = 440U;
    private const uint Scroll = 362U;

    public enum Breaker
    {
        Moved,
        Hurt,
        BlowSwallowedWhole,
        Attacked,
        Ate,
        Built,
        Mounted,
        Duel,
        Died,
        StationGone,
    }

    [Theory]
    [InlineData(Breaker.Moved, JourneyStop.Moved)]
    [InlineData(Breaker.Hurt, JourneyStop.Struck)]
    [InlineData(Breaker.BlowSwallowedWhole, JourneyStop.Struck)]
    [InlineData(Breaker.Attacked, JourneyStop.Acted)]
    [InlineData(Breaker.Ate, JourneyStop.Acted)]
    [InlineData(Breaker.Built, JourneyStop.Acted)]
    [InlineData(Breaker.Mounted, JourneyStop.Mounted)]
    [InlineData(Breaker.Duel, JourneyStop.Duel)]
    [InlineData(Breaker.Died, JourneyStop.Died)]
    [InlineData(Breaker.StationGone, JourneyStop.GoalGone)]
    public async Task Disturbed_TheBalloonDoesNotTakeThem(Breaker breaker, JourneyStop told)
    {
        JourneyWorlds worlds = await JourneyWorlds.StartAsync().ConfigureAwait(true);
        AuthoritativeWorld overworld = worlds.World;
        (int X, int Y) balloon = await BeginBalloonAsync(worlds).ConfigureAwait(true);
        Step(worlds, 10);

        Disturb(worlds, breaker, balloon);
        Step(worlds, JourneySteps.LongestTicks);

        worlds.World.Should().BeSameAs(overworld);
        worlds.Hero.Journey.Should().BeNull();
        worlds.Sink.Journeys[^1].Should().Be((JourneyWorlds.Conn, JourneyPhase.Broken, JourneyKind.Balloon, told, 0U));
    }

    [Fact]
    public async Task ABlowInTheLastTick_WinsOverTheJourney()
    {
        JourneyWorlds worlds = await JourneyWorlds.StartAsync().ConfigureAwait(true);
        AuthoritativeWorld overworld = worlds.World;
        _ = await BeginBalloonAsync(worlds).ConfigureAwait(true);
        int ticks = (2 * TestWorld.TickRate) - 1;
        Step(worlds, ticks);
        worlds.Hero.Journey.Should().NotBeNull("the last tick is still to come");

        worlds.Hero.LastCombatDamageTick = overworld.CurrentTick;
        Step(worlds, 1);

        worlds.World.Should().BeSameAs(overworld);
        worlds.Sink.Journeys[^1].Reason.Should().Be(JourneyStop.Struck);
    }

    [Fact]
    public async Task Undisturbed_TheBalloonTakesThemAfterItsTime()
    {
        JourneyWorlds worlds = await JourneyWorlds.StartAsync().ConfigureAwait(true);
        _ = await BeginBalloonAsync(worlds).ConfigureAwait(true);

        Step(worlds, (2 * TestWorld.TickRate) - 1);
        worlds.World.WorldId.Should().Be("overworld");
        Step(worlds, 3);

        worlds.World.WorldId.Should().Be("skyhaven");
    }

    [Fact]
    public async Task Leaving_EndsThePreparation()
    {
        JourneyWorlds worlds = await JourneyWorlds.StartAsync().ConfigureAwait(true);
        AuthoritativeWorld overworld = worlds.World;
        _ = await BeginBalloonAsync(worlds).ConfigureAwait(true);

        overworld.LeaveWorld(JourneyWorlds.Conn).Should().BeTrue();
        Step(worlds, JourneySteps.LongestTicks);

        foreach (AuthoritativeWorld other in worlds.Directory.Worlds.Where(w => w.WorldId != "overworld"))
        {
            other.Players.TryGetByConnection(JourneyWorlds.Conn, out _).Should().BeFalse();
        }
        worlds.Sink.Journeys.Should().NotContain(j => j.Phase == JourneyPhase.Departed);
    }

    [Fact]
    public async Task AScrollWhoseReadingIsBroken_StaysInTheBag()
    {
        JourneyWorlds worlds = await JourneyWorlds.StartAsync().ConfigureAwait(true);
        PlayerState hero = worlds.Hero;
        hero.Inventory.SetSlot(0, new ItemSlot(Scroll, 1));
        worlds.Directory.EnqueueAttackInput(JourneyWorlds.Conn, 0UL, Vector2.Zero, 0);
        Step(worlds, 10);
        hero.Journey.Should().NotBeNull();

        Disturb(worlds, Breaker.Hurt, default);
        Step(worlds, JourneySteps.LongestTicks);

        hero.Inventory.CountItem(Scroll).Should().Be(1);
        worlds.World.WorldId.Should().Be("overworld");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ReadingAScroll_ACastOrAnAttackFromAnotherSlot_BreaksTheReading(bool cast)
    {
        JourneyWorlds worlds = await JourneyWorlds.StartAsync().ConfigureAwait(true);
        PlayerState hero = worlds.Hero;
        hero.Inventory.SetSlot(0, new ItemSlot(Scroll, 1));
        worlds.Directory.EnqueueAttackInput(JourneyWorlds.Conn, 0UL, Vector2.Zero, 0);
        // Long enough for the reading's own lock to pass, so the next press is served in its tick.
        Step(worlds, TestWorld.TickRate * 2);
        hero.Journey.Should().NotBeNull();

        // An empty hand in the other slot, so nothing but the press itself can break the reading.
        const byte OtherSlot = 5;
        hero.Inventory.SetSlot(OtherSlot, default);
        byte ability = cast ? AbilityInputEncoding.EncodeSkill(1) : OtherSlot;
        worlds.Directory.EnqueueAttackInput(JourneyWorlds.Conn, 0UL, worlds.Position + new Vector2(40f, 0f), ability);
        Step(worlds, JourneySteps.LongestTicks);

        worlds.World.WorldId.Should().Be("overworld");
        worlds.Sink.Journeys[^1].Should().Be((JourneyWorlds.Conn, JourneyPhase.Broken, JourneyKind.Recall, JourneyStop.Acted, 0U));
        hero.Inventory.CountItem(Scroll).Should().Be(1);
    }

    private static async Task<(int X, int Y)> BeginBalloonAsync(JourneyWorlds worlds)
    {
        (int x, int y) = OverworldBalloon.WalkTo(worlds.World, JourneyWorlds.Conn);
        WorldTransferOutcome outcome = await worlds.Directory.SubmitPortalInteractAsync(JourneyWorlds.Conn, "skyhaven", x, y)
            .ConfigureAwait(true);
        outcome.Told.Should().BeTrue();
        worlds.Hero.Journey.Should().NotBeNull();
        return (x, y);
    }

    private static void Step(JourneyWorlds worlds, int ticks)
    {
        for (int tick = 0; tick < ticks; tick++)
        {
            worlds.Directory.StepFixedTick();
        }
    }

    private static void Disturb(JourneyWorlds worlds, Breaker breaker, (int X, int Y) balloon)
    {
        AuthoritativeWorld world = worlds.World;
        PlayerState hero = worlds.Hero;
        switch (breaker)
        {
            case Breaker.Moved:
                worlds.StandAt(worlds.Position + new Vector2(0f, 12f));
                break;
            case Breaker.Hurt:
                HealthComponent health = world.Simulation.Entities.GetHealth(hero.Entity);
                world.Simulation.Entities.SetHealth(hero.Entity, new HealthComponent(health.Current - 1f, health.Max));
                break;
            case Breaker.BlowSwallowedWhole:
                // A shield that takes all of a blow leaves only its time behind.
                hero.LastCombatDamageTick = world.CurrentTick;
                break;
            case Breaker.Attacked:
                worlds.Directory.EnqueueAttackInput(JourneyWorlds.Conn, 0UL, worlds.Position + new Vector2(40f, 0f), 0);
                break;
            case Breaker.Ate:
                hero.EatingSlot = 0;
                break;
            case Breaker.Built:
                // Taking down a wall of one's own is work.
                (int wallX, int wallY) = ((int)MathF.Floor(worlds.Position.X / world.TileSize), (int)MathF.Floor(worlds.Position.Y / world.TileSize) - 1);
                worlds.PlaceOwned(wallX, wallY, StructureKind.WoodWall);
                world.TryDemolishStructure(JourneyWorlds.Conn, wallX, wallY).Status.Should().Be(OpStatus.Ok);
                break;
            case Breaker.Mounted:
                hero.Inventory.SetSlot(0, new ItemSlot(Horse, 1, InstanceId: 1UL, Durability: 10f));
                world.TrySelectHotbarSlot(JourneyWorlds.Conn, 0).Should().Be(OpStatus.Ok);
                break;
            case Breaker.Duel:
                hero.Bout = new DuelFighter(
                    new ActiveDuel(1U, JourneyWorlds.Conn, JourneyWorlds.Conn + 1UL, 0UL, TestWorld.TickRate), hero, hero);
                break;
            case Breaker.Died:
                hero.IsDead = true;
                break;
            case Breaker.StationGone:
                world.Chunks.Buildings.TryDemolishStructure(balloon.X, balloon.Y).Should().BeTrue();
                break;
            default:
                break;
        }
    }
}
