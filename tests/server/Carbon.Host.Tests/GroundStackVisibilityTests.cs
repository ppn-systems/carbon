// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>What the clients near a stack on the ground are told while its amount changes.</summary>
public sealed class GroundStackVisibilityTests
{
    private const ulong Picker = 1UL;
    private const ulong Bystander = 2UL;
    private const ulong Stranger = 3UL;
    private const uint Logs = StarterGameCatalog.WoodLog;

    // Beyond the radius at which an entity enters a view, inside the radius a nearby broadcast reaches.
    private const float StrangerDistance = 800f;

    [Fact]
    public void PickUp_OnlyAPartFitsTheBag_EveryObserverThatKnewTheStackStillKnowsIt()
    {
        Fixture f = new();
        ulong stack = f.DropLogs(5, f.Origin);
        f.World.StepFixedTick();
        f.FillBag(f.Player(Picker), room: 2);
        f.Knows(Picker, stack).Should().BeTrue();
        f.Knows(Bystander, stack).Should().BeTrue();

        f.World.EnqueuePickupLoot(Picker, stack).Should().Be(OpStatus.Ok);
        f.World.StepFixedTick();

        f.Knows(Picker, stack).Should().BeTrue("three logs still lie there");
        f.Knows(Bystander, stack).Should().BeTrue("three logs still lie there");
        f.LastSeenCount(Bystander, stack).Should().Be(3);
        f.Sink.Visibility.Should().NotContain(v => v.ConnectionId == Stranger && v.NetworkId == stack);
    }

    [Fact]
    public void Drop_ThatMergesIntoAStack_EveryObserverThatKnewTheStackStillKnowsIt()
    {
        Fixture f = new();
        ulong stack = f.DropLogs(3, f.Origin);
        f.World.StepFixedTick();

        f.World.GroundLoot.Spawn(f.Origin + new Vector2(8f, 0f), new ItemSlot(Logs, 4));
        f.World.StepFixedTick();

        f.World.GroundLoot.Count.Should().Be(1, "the second drop merged");
        f.Knows(Picker, stack).Should().BeTrue();
        f.Knows(Bystander, stack).Should().BeTrue();
        f.LastSeenCount(Picker, stack).Should().Be(7);
        f.Sink.Visibility.Should().NotContain(v => v.ConnectionId == Stranger && v.NetworkId == stack);
    }

    private sealed class Fixture
    {
        public Fixture()
        {
            this.World = new AuthoritativeWorld(new AuthoritativeWorldDependencies
            {
                WorldSeed = 1337UL,
                TickRate = 30,
                GeneratorKind = "procedural",
                ChunkDeltaStore = Substitute.For<IChunkDeltaStore>(),
                CharacterStore = Substitute.For<ICharacterStore>(),
                OutboundSink = this.Sink,
                Creatures = TestCreatures.WithoutWanderers(),
                Entropy = TestGameplayEntropy.Create(183UL),
            });

            Vector2 spawn = this.World.DefaultSpawnWorldPosition;
            this.Origin = spawn + new Vector2(60f, 0f);
            this.Enter(Picker, spawn);
            this.Enter(Bystander, spawn + new Vector2(-60f, 0f));
            this.Enter(Stranger, spawn);
            this.World.Simulation.Entities.GetTransform(this.Player(Stranger).Entity).Position = this.Origin + new Vector2(StrangerDistance, 0f);
            this.World.StepFixedTick();
        }

        public AuthoritativeWorld World { get; }

        public AuthoritativeWorldMultiplayerTests.RecordingOutboundSink Sink { get; } = new();

        public Vector2 Origin { get; }

        public PlayerState Player(ulong connection)
        {
            this.World.Players.TryGetByConnection(connection, out PlayerState? state).Should().BeTrue();
            return state!;
        }

        public ulong DropLogs(int quantity, Vector2 at)
        {
            this.World.GroundLoot.Spawn(at, new ItemSlot(Logs, quantity));
            this.World.StepFixedTick();
            return this.Sink.Spawns.Last(s => s.Snapshot.Kind == EntityKind.LootDrop).Snapshot.NetworkId;
        }

        /// <summary>Leaves the bag with room for exactly <paramref name="room"/> more logs.</summary>
        public void FillBag(PlayerState state, int room)
        {
            this.World.ItemRules.ItemCatalog.TryGet(Logs, out ItemCatalogEntry? logs).Should().BeTrue();
            int max = logs!.MaxStack;
            for (int i = 0; i < PlayerInventoryLayout.HeadSlot; i++)
            {
                state.Inventory.SetSlot(i, new ItemSlot(StarterGameCatalog.IronSword, 1, 0, 200f));
            }

            state.Inventory.SetSlot(0, new ItemSlot(Logs, max - room));
        }

        /// <summary>What a client holds after it applied every spawn and despawn in the order they were sent.</summary>
        public bool Knows(ulong connection, ulong networkId)
        {
            HashSet<ulong> known = [];
            foreach ((ulong to, ulong id, bool isSpawn) in this.Sink.Visibility)
            {
                if (to == connection)
                {
                    _ = isSpawn ? known.Add(id) : known.Remove(id);
                }
            }

            return known.Contains(networkId);
        }

        public int LastSeenCount(ulong connection, ulong networkId) =>
            this.Sink.Spawns.Last(s => s.ConnectionId == connection && s.Snapshot.NetworkId == networkId).Snapshot.LootCount;

        private void Enter(ulong connection, Vector2 at)
        {
            CharacterRecord record = new(
                Guid.NewGuid(), Guid.NewGuid(), $"Hero{connection}", Power: 100UL, Look: default, PositionX: at.X, PositionY: at.Y,
                CurrentHealth: 100f, MaxHealth: 100f, SelectedHotbarSlot: 0, InventoryBlob: [],
                UpdatedAtUtc: DateTimeOffset.UnixEpoch, Flags: CharacterTraits.StarterLoadoutGranted);
            this.World.TryEnterWorld(connection, record).Status.Should().Be(OpStatus.Ok);
            this.Player(connection).IsGodMode = true;
        }
    }
}
