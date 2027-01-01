// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Snapshots.Entities;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Application.World.Projectiles;
using Carbon.Combat.Duels;
using Carbon.Contracts.Entities.Duels;
using Carbon.Contracts.Entities.Presence;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>A shot says to each who sees it whose side it is on (ADR-169).</summary>
public sealed class ShotSideWorldTests
{
    [Fact]
    public async Task The_shot_of_an_opponent_is_hostile_to_the_opponent_only()
    {
        SpawnRecordingSink sink = new();
        using GuildWarFixture f = await GuildWarFixture.CreateAsync(sink: sink).ConfigureAwait(true);
        ulong[] red = await f.GuildAsync("RED", 3).ConfigureAwait(true);
        ulong[] blue = await f.GuildAsync("BLU", 3).ConfigureAwait(true);
        await f.StartWarAsync(red, blue).ConfigureAwait(true);
        ulong[] all = [.. red, .. blue];
        Vector2 middle = f.Position(red[0]);
        for (int i = 0; i < all.Length; i++)
        {
            f.Place(all[i], middle + new Vector2(0f, i * 40f));
        }

        f.Step(2);

        ulong shot = Shoot(f.Field, f.Player(red[0]), fromPlayer: true, middle + new Vector2(30f, -60f));
        f.Step(1);

        sink.Of(shot, red[0]).Should().BeFalse("the one who fired it");
        sink.Of(shot, red[1]).Should().BeFalse("a friend");
        sink.Of(shot, blue[0]).Should().BeTrue("an opponent");
        sink.Of(shot, blue[1]).Should().BeTrue("another opponent");
    }

    [Fact]
    public void The_shot_of_an_opponent_is_hostile_to_the_opponent_only_in_a_duel()
    {
        SpawnRecordingSink sink = new();
        using TickAllocationHarness harness = TickAllocationHarness.Create(players: 3, sink);
        harness.Step();
        AuthoritativeWorld world = harness.World;
        world.Players.TryGetByConnection(harness.Connections[0], out PlayerState? first).Should().BeTrue();
        world.Players.TryGetByConnection(harness.Connections[1], out PlayerState? second).Should().BeTrue();
        world.DuelRules.ApplyLocked(harness.Connections[0], DuelAction.Invite, second!.Session.PlayerNetworkId).Should().Be(DuelResult.None);
        world.DuelRules.ApplyLocked(harness.Connections[1], DuelAction.Accept, first!.Session.PlayerNetworkId).Should().Be(DuelResult.None);
        for (int i = 0; i < 300; i++)
        {
            harness.Step();
        }

        Vector2 at = world.DefaultSpawnWorldPosition;
        ulong shot = Shoot(world, first, fromPlayer: true, at + new Vector2(30f, -60f));
        harness.Step();

        sink.Of(shot, harness.Connections[0]).Should().BeFalse("the one who fired it");
        sink.Of(shot, harness.Connections[1]).Should().BeTrue("the opponent");
        sink.Of(shot, harness.Connections[2]).Should().BeFalse("an onlooker");
    }

    [Fact]
    public async Task A_monsters_shot_is_hostile_to_all()
    {
        SpawnRecordingSink sink = new();
        using GuildWarFixture f = await GuildWarFixture.CreateAsync(sink: sink).ConfigureAwait(true);
        ulong[] red = await f.GuildAsync("RED", 3).ConfigureAwait(true);
        AuthoritativeWorld world = f.WorldOf(red[0]);
        f.Place(red[1], f.Position(red[0]) + new Vector2(0f, 40f));
        world.StepFixedTick();

        ulong shot = Shoot(world, f.Player(red[0]), fromPlayer: false, f.Position(red[0]) + new Vector2(30f, -60f));
        world.StepFixedTick();

        sink.Of(shot, red[0]).Should().BeTrue();
        sink.Of(shot, red[1]).Should().BeTrue();
    }

    private static ulong Shoot(AuthoritativeWorld world, PlayerState owner, bool fromPlayer, Vector2 origin)
    {
        Entity shot = world.Projectiles.Spawn(
            origin,
            new ProjectileState(
                    Entity: default,
                    OwnerNetworkId: fromPlayer ? owner.Session.PlayerNetworkId : 999_999UL,
                    OwnerConnectionId: fromPlayer ? owner.Session.ConnectionId : 0UL,
                    FromPlayer: fromPlayer,
                    VisualArchetype: 1,
                    Damage: 1f,
                    IsCritical: false,
                    Velocity: new Vector2(1f, 0f),
                    RemainingTicks: 90U,
                    BoutId: owner.Bout?.BoutId ?? 0U,
                    Shooter: origin));
        world.Simulation.TryGetNetworkIdentity(shot, out NetworkIdentity identity).Should().BeTrue();
        return identity.NetworkId;
    }

    private sealed class SpawnRecordingSink : TestSinks
    {
        private readonly Dictionary<(ulong Shot, ulong Connection), bool> _spawns = [];

        public bool Of(ulong shot, ulong connection)
        {
            _spawns.Should().ContainKey((shot, connection), "they see the shot");
            return _spawns[(shot, connection)];
        }

        public override void SendEntityEnteredViewEvent(ulong connectionId, in EntitySpawnSnapshot spawn)
        {
            if (spawn.Kind == EntityKind.Projectile)
            {
                _spawns[(spawn.NetworkId, connectionId)] = spawn.IsHostile;
            }
        }
    }
}
