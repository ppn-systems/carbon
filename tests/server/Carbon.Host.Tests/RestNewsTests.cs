// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Application.World;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Vitals;
using Carbon.Contracts.Maps.Building;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Simulation.ECS;
using Carbon.Simulation.Networking;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Who hears how a player rests, and when (ADR-206 D3, D4).</summary>
public sealed class RestNewsTests
{
    private const ulong Sleeper = 961UL;
    private const ulong Watcher = 962UL;

    [Fact]
    public void LyingDown_IsToldToTheSleeperAndToWhoeverSeesThem()
    {
        Camp camp = new();
        camp.PutBed(1, -1);
        camp.Enter(Sleeper, 0f);
        camp.Enter(Watcher, 3f);
        camp.Step(2);

        camp.World.TrySetResting(Sleeper, rest: true).Should().Be(OpStatus.Ok);
        camp.Step(1);

        camp.Told(Sleeper, Sleeper).Should().Be(camp.InBed(1, -1));
        camp.Told(Watcher, Sleeper).Should().Be(camp.InBed(1, -1));
    }

    [Fact]
    public void SomeoneWhoComesLater_IsToldAsTheSleeperComesIntoView()
    {
        Camp camp = new();
        camp.PutBed(1, -1);
        camp.Enter(Sleeper, 0f);
        camp.World.TrySetResting(Sleeper, rest: true).Should().Be(OpStatus.Ok);
        camp.Step(2);

        camp.Enter(Watcher, 3f);
        camp.Step(2);

        camp.Told(Watcher, Sleeper).Should().Be(camp.InBed(1, -1));
        int spawned = camp.Sink.Log.IndexOf($"spawn {Watcher} {camp.IdOf(Sleeper)}");
        spawned.Should().BeGreaterThanOrEqualTo(0).And.BeLessThan(camp.Sink.Log.IndexOf($"rest {Watcher} {camp.IdOf(Sleeper)}"));
    }

    [Theory]
    [InlineData("gets up")]
    [InlineData("steps")]
    [InlineData("loses the bed")]
    [InlineData("is cut off in a fight")]
    public void EveryEndOfARest_IsToldToTheOthersInTheSameTick(string ending)
    {
        Camp camp = new();
        camp.PutBed(1, -1);
        camp.Enter(Sleeper, 0f);
        camp.Enter(Watcher, 3f);
        camp.World.TrySetResting(Sleeper, rest: true).Should().Be(OpStatus.Ok);
        camp.Step(2);
        ulong id = camp.IdOf(Sleeper);

        switch (ending)
        {
            case "gets up":
                camp.World.TrySetResting(Sleeper, rest: false).Should().Be(OpStatus.Ok);
                break;
            case "steps":
                camp.World.EnqueueMoveInput(Sleeper, 1U, new Vector2(-1f, 0f), sprint: false);
                break;
            case "loses the bed":
                camp.World.Chunks.Buildings.ApplyDamage(camp.TileX + 1, camp.TileY - 1, 50_000f, out _).Should().BeTrue();
                break;
            default:
                camp.State(Sleeper).LastCombatDamageTick = camp.World.CurrentTick;
                camp.World.LeaveWorld(Sleeper).Should().BeTrue();
                break;
        }

        camp.Step(1);

        camp.Told(Watcher, id).Should().Be((RestMode.None, 0, 0));
    }

    [Fact]
    public void ABedThatGoesDuringTheTick_EndsTheRestInThatTick()
    {
        Camp camp = new();
        camp.PutBed(1, -1);
        camp.Enter(Sleeper, 0f);
        camp.Enter(Watcher, 3f);
        camp.World.TrySetResting(Sleeper, rest: true).Should().Be(OpStatus.Ok);
        camp.Step(2);
        ulong id = camp.IdOf(Sleeper);

        // The tick by hand: the bed falls with the lightning, long after the players were prepared.
        foreach (WorldStep step in camp.World.TickOrder.Locked)
        {
            step.Run();
            if (step.Name == "lightning")
            {
                camp.World.Chunks.Buildings.ApplyDamage(camp.TileX + 1, camp.TileY - 1, 50_000f, out _).Should().BeTrue();
            }
        }

        camp.World.TickOrder.RunUnlocked();

        camp.Told(Watcher, id).Should().Be((RestMode.None, 0, 0));
    }

    [Theory]
    [InlineData(100f)]
    [InlineData(1f)]
    public void ASleeperStruckOrKilledByAMonster_IsToldUp(float health)
    {
        Camp camp = new();
        EntitySpawnSnapshot monster = camp.FindMonster();
        int x = (int)MathF.Floor((monster.PositionX + 12f) / 32f);
        int y = (int)MathF.Floor(monster.PositionY / 32f);
        camp.World.Chunks.Buildings.ForcePlaceStructure(x, y, StructureKind.WoodBed);
        camp.Enter(Sleeper, monster.PositionX + 12f, monster.PositionY, health);
        camp.World.TrySetResting(Sleeper, rest: true).Should().Be(OpStatus.Ok);
        camp.State(Sleeper).RestMode.Should().Be(RestMode.Sleeping);
        ulong id = camp.IdOf(Sleeper);

        for (int tick = 0; tick < 1_200 && camp.State(Sleeper).RestMode != RestMode.None; tick++)
        {
            camp.Step(1);
        }

        camp.State(Sleeper).IsDead.Should().Be(health <= 1f);
        camp.Told(Sleeper, id).Should().Be((RestMode.None, 0, 0));
    }

    [Fact]
    public void ASleeperWhoLeaves_GoesOutOfViewOfTheOthers()
    {
        Camp camp = new();
        camp.PutBed(1, -1);
        camp.Enter(Sleeper, 0f);
        camp.Enter(Watcher, 3f);
        camp.World.TrySetResting(Sleeper, rest: true).Should().Be(OpStatus.Ok);
        camp.Step(2);
        ulong id = camp.IdOf(Sleeper);

        camp.World.LeaveWorld(Sleeper).Should().BeTrue();
        camp.Step(2);

        camp.Sink.Log.Should().Contain($"left {Watcher} {id}");
    }

    [Fact]
    public void ASleeperOutOfViewAndBackAgain_IsToldAgain()
    {
        Camp camp = new();
        camp.PutBed(1, -1);
        camp.Enter(Sleeper, 0f);
        camp.Enter(Watcher, 3f);
        camp.World.TrySetResting(Sleeper, rest: true).Should().Be(OpStatus.Ok);
        camp.Step(2);
        ulong id = camp.IdOf(Sleeper);

        camp.Move(Watcher, 200f);
        camp.Step(5);
        camp.Sink.Log.Should().Contain($"left {Watcher} {id}");
        camp.Sink.Log.Clear();
        camp.Move(Watcher, 3f);
        camp.Step(5);

        camp.Told(Watcher, id).Should().Be(camp.InBed(1, -1));
    }

    [Fact]
    public void TwoAtOneBed_TheSecondSitsAndIsToldSo()
    {
        Camp camp = new();
        camp.PutBed(1, -1);
        camp.Enter(Sleeper, 0f);
        camp.Enter(Watcher, 0f);
        camp.Step(1);

        camp.World.TrySetResting(Sleeper, rest: true).Should().Be(OpStatus.Ok);
        camp.World.TrySetResting(Watcher, rest: true).Should().Be(OpStatus.Ok);
        camp.Step(1);

        camp.State(Sleeper).RestMode.Should().Be(RestMode.Sleeping);
        camp.Told(Sleeper, Watcher).Should().Be((RestMode.Sitting, 0, 0));
    }

    [Fact]
    public void ASecondBedInReach_TakesTheSecondSleeper()
    {
        Camp camp = new();
        camp.PutBed(1, -1);
        camp.PutBed(-1, -1);
        camp.Enter(Sleeper, 0f);
        camp.Enter(Watcher, 0f);
        camp.Step(1);

        camp.World.TrySetResting(Sleeper, rest: true).Should().Be(OpStatus.Ok);
        camp.World.TrySetResting(Watcher, rest: true).Should().Be(OpStatus.Ok);
        camp.Step(1);

        RestMode[] modes = [camp.State(Sleeper).RestMode, camp.State(Watcher).RestMode];
        modes.Should().AllBeEquivalentTo(RestMode.Sleeping);
        camp.State(Sleeper).RestBedTileX.Should().NotBe(camp.State(Watcher).RestBedTileX);
    }

    [Fact]
    public void AFlyer_MayNotRest()
    {
        Camp camp = new();
        camp.PutBed(1, -1);
        camp.Enter(Sleeper, 0f, CharacterTraits.CreativeMode | CharacterTraits.CreativeFlying);
        camp.Step(1);

        camp.World.TrySetResting(Sleeper, rest: true).Should().Be(OpStatus.Forbidden);
    }

    // Open ground far from the spawn, with a hero's place in the middle of one tile.
    private sealed class Camp
    {
        public Camp()
        {
            this.World = TestWorld.Create(this.Sink, d => d with
            {
                Entropy = TestGameplayEntropy.Create(4UL),
                Time = new ManualClock(DateTimeOffset.FromUnixTimeSeconds(1_800_000_000L)),
            });
            for (int y = this.TileY - 4; y <= this.TileY + 4; y++)
            {
                for (int x = this.TileX - 4; x <= this.TileX + 4; x++)
                {
                    this.World.Chunks.LayTile(x, y, new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, false, 0));
                }
            }
        }

        public RestSink Sink { get; } = new();

        public AuthoritativeWorld World { get; }

        public int TileX => 1200;

        public int TileY => -6000;

        public (RestMode Mode, int X, int Y) InBed(int dx, int dy) => (RestMode.Sleeping, this.TileX + dx, this.TileY + dy);

        // A bed on two tiles, its head to the north.
        public void PutBed(int dx, int dy)
        {
            for (int part = 0; part < 2; part++)
            {
                (int x, int y) = (this.TileX + dx, this.TileY + dy + part);
                this.World.Chunks.Buildings.ForcePlaceStructure(x, y, StructureKind.WoodBed);
                this.World.Chunks.Records.SetRecord(x, y, new StructureRecord(0, 0, (byte)part, StructureRotation.North, StructureKind.None));
            }
        }

        public void Enter(ulong connectionId, float tilesEast, CharacterTraits traits = default) =>
            this.Enter(connectionId, (this.TileX + 0.5f + tilesEast) * 32f, (this.TileY + 0.5f) * 32f, 100f, traits);

        public void Enter(ulong connectionId, float x, float y, float health, CharacterTraits traits = default)
        {
            CharacterRecord character = new(
                Guid.NewGuid(), Guid.NewGuid(), $"Camper{connectionId}", 1, default, x, y, health, 100f, 0,
                InventoryBinaryCodec.Serialize(new InventoryContainer(PlayerInventoryLayout.TotalCapacity)), ManualClock.DefaultStart, Flags: traits);
            this.World.TryEnterWorld(connectionId, character).Status.Should().Be(OpStatus.Ok);
        }

        // A probe walks the wilderness until a monster comes into its view.
        public EntitySpawnSnapshot FindMonster()
        {
            for (ulong probe = 1UL; probe <= 12UL; probe++)
            {
                this.Enter(700UL + probe, ((probe * 32UL) + 16UL) * 32f, 16f * 32f, 100f);
                this.Step(1);
                if (this.Sink.Monsters.Count > 0)
                {
                    return this.Sink.Monsters[0];
                }
            }

            throw new InvalidOperationException("wilderness chunks should populate monsters");
        }

        public void Step(int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                this.World.StepFixedTick();
            }
        }

        public PlayerState State(ulong connectionId)
        {
            this.World.Players.TryGetByConnection(connectionId, out PlayerState? state).Should().BeTrue();
            return state!;
        }

        public ulong IdOf(ulong connectionId) => this.State(connectionId).Session.PlayerNetworkId;

        public void Move(ulong connectionId, float tilesEast)
        {
            Entity entity = this.State(connectionId).Entity;
            this.World.Simulation.Entities.GetTransform(entity).Position = new Vector2((this.TileX + 0.5f + tilesEast) * 32f, (this.TileY + 0.5f) * 32f);
            this.World.Simulation.MarkDirty(entity, EntityDirtyMask.Transform);
        }

        // What the observer was last told of the player of a connection, or of a network id.
        public (RestMode Mode, int X, int Y) Told(ulong observer, ulong who)
        {
            ulong id = who is Sleeper or Watcher ? this.IdOf(who) : who;
            return this.Sink.Rests.Last(rest => rest.Observer == observer && rest.Id == id).Value;
        }
    }

    private sealed class RestSink : TestSinks
    {
        public List<(ulong Observer, ulong Id, (RestMode Mode, int X, int Y) Value)> Rests { get; } = [];

        /// <summary>Gets what was sent, in the order it was sent.</summary>
        public List<string> Log { get; } = [];

        public override void SendRestChangedEvent(ReadOnlySpan<ulong> recipientConnectionIds, ulong networkId, RestMode mode, int bedTileX, int bedTileY)
        {
            foreach (ulong recipient in recipientConnectionIds)
            {
                this.Rests.Add((recipient, networkId, (mode, bedTileX, bedTileY)));
                this.Log.Add($"rest {recipient} {networkId}");
            }
        }

        public List<EntitySpawnSnapshot> Monsters { get; } = [];

        public override void SendEntityEnteredViewEvent(ulong connectionId, in EntitySpawnSnapshot spawn)
        {
            this.Log.Add($"spawn {connectionId} {spawn.NetworkId}");
            if (spawn.Kind == EntityKind.Monster)
            {
                this.Monsters.Add(spawn);
            }
        }

        public override void SendEntityLeftViewEvent(ulong connectionId, ulong networkId) => this.Log.Add($"left {connectionId} {networkId}");
    }
}
