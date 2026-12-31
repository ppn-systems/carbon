// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.World.Snapshots.Entities;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Identity.Characters;
using Carbon.Items.Containers;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Whatever a tick changes on a body, it changes before anybody is told of the body (ADR-169).</summary>
public sealed class ChangeBeforeTellingTests
{
    [Fact]
    public void Healing_IsHeardByEveryOnlooker_WhoeverIsServedFirst()
    {
        HealthHearingSink sink = new();
        using TickAllocationHarness harness = TickAllocationHarness.Create(players: 2, sink);
        harness.Step();
        AuthoritativeWorld world = harness.World;
        PlayerState[] players = [Player(world, harness.Connections[0]), Player(world, harness.Connections[1])];
        for (int i = 0; i < players.Length; i++)
        {
            HealthComponent full = world.Simulation.Entities.GetHealth(players[i].Entity);
            world.Simulation.Entities.SetHealth(players[i].Entity, new HealthComponent(full.Max / 2f, full.Max));
            world.Simulation.MarkDirty(players[i].Entity, EntityDirtyMask.Health);
        }

        for (int tick = 0; tick < TestWorld.TickRate * 3; tick++)
        {
            harness.Step();
            for (int observer = 0; observer < players.Length; observer++)
            {
                PlayerState other = players[1 - observer];
                sink.Heard(players[observer].Session.ConnectionId, other.Session.PlayerNetworkId)
                    .Should().Be(world.Simulation.Entities.GetHealth(other.Entity).Current, $"observer {observer} at tick {tick}");
            }
        }
    }

    [Fact]
    public async Task AJourneyBrokenOff_TakesItsSignAwayForAnOnlooker()
    {
        const ulong Onlooker = 188UL;
        JourneyWorlds worlds = await JourneyWorlds.StartAsync().ConfigureAwait(true);
        Vector2 at = worlds.Position;
        worlds.Directory.TryEnterWorld(
            Onlooker,
            new CharacterRecord(
                Guid.NewGuid(), Guid.NewGuid(), "Onlooker", 1, new CharacterLook(1, 0, []), at.X, at.Y, 100f, 100f, 0, [],
                ManualClock.DefaultStart, WorldId: "overworld")).Status.Should().Be(OpStatus.Ok);
        PlayerState hero = worlds.Hero;
        hero.Inventory.SetSlot(0, new ItemSlot(JourneyWorlds.RecallScroll, 1));
        worlds.World.TrySelectHotbarSlot(JourneyWorlds.Conn, 0).Should().Be(OpStatus.Ok);
        worlds.Directory.EnqueueAttackInput(JourneyWorlds.Conn, 0UL, Vector2.Zero, 0);
        for (int tick = 0; tick < 10; tick++)
        {
            worlds.Directory.StepFixedTick();
        }

        ActorVisualEffectMask sign = (ActorVisualEffectMask)worlds.Sink.LastVisualEffects[hero.Session.PlayerNetworkId];
        sign.Should().HaveFlag(ActorVisualEffectMask.Preparing);

        hero.LastCombatDamageTick = worlds.World.CurrentTick;
        worlds.Directory.StepFixedTick();

        hero.Journey.Should().BeNull();
        ((ActorVisualEffectMask)worlds.Sink.LastVisualEffects[hero.Session.PlayerNetworkId])
            .Should().NotHaveFlag(ActorVisualEffectMask.Preparing);
    }

    private static PlayerState Player(AuthoritativeWorld world, ulong connectionId)
    {
        world.Players.TryGetByConnection(connectionId, out PlayerState? state).Should().BeTrue();
        return state!;
    }

    private sealed class HealthHearingSink : TestSinks
    {
        private readonly Dictionary<(ulong Connection, ulong Body), float> _heard = [];

        public float Heard(ulong connectionId, ulong body) => _heard[(connectionId, body)];

        public override void SendEntityDeltaBatchEvent(
            ulong connectionId, ulong serverTick, uint lastProcessedClientTick, float selfX, float selfY, ReadOnlySpan<EntityDeltaEntry> entries)
        {
            foreach (EntityDeltaEntry entry in entries)
            {
                _heard[(connectionId, entry.NetworkId)] = entry.CurrentHealth;
            }
        }
    }
}
