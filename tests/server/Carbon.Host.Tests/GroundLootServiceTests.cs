// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Carbon.Application.World.Core;
using Carbon.Application.World.Core.Spatial;
using Carbon.Application.World.Core.Time;
using Carbon.Application.World.Loot;
using Carbon.Economy;
using Carbon.Economy.Loot;
using Carbon.Items.Catalog;
using Carbon.Items.Components;
using Carbon.Items.Containers;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

public sealed class GroundLootServiceTests
{
    private const uint StackableItemId = 4U;

    [Fact]
    public void Spawn_SameStackableItemNearExistingStack_MergesIntoIt()
    {
        Harness h = new();

        h.Loot.Spawn(new Vector2(100f, 100f), new ItemSlot(StackableItemId, 3));
        h.Loot.Spawn(new Vector2(110f, 100f), new ItemSlot(StackableItemId, 2));

        h.Book.Count.Should().Be(1, "the second drop lands within the merge radius of the first stack");
        h.Book.TryGet(h.FirstNetworkId, out GroundDrop entry).Should().BeTrue();
        entry.Item.Quantity.Should().Be(5);
        h.ChangedStacks.Should().ContainSingle().Which.Should().Be(h.FirstNetworkId);
    }

    [Fact]
    public void Spawn_SameItemFarFromExistingStack_CreatesSecondStack()
    {
        Harness h = new();

        h.Loot.Spawn(new Vector2(100f, 100f), new ItemSlot(StackableItemId, 3));
        h.Loot.Spawn(new Vector2(200f, 100f), new ItemSlot(StackableItemId, 2));

        h.Book.Count.Should().Be(2);
        h.ChangedStacks.Should().BeEmpty();
    }

    [Fact]
    public void CollectAutoPickupCandidates_DuringDropGracePeriod_ReturnsNothingThenTheStack()
    {
        Harness h = new();
        h.Loot.Spawn(new Vector2(100f, 100f), new ItemSlot(StackableItemId, 1));
        List<ulong> candidates = [];

        h.Walkover.Collect(new Vector2(100f, 100f), System.Guid.Empty, candidates);
        candidates.Should().BeEmpty("a just-dropped stack is not auto-collected immediately");

        h.Tick += 12;
        h.Walkover.Collect(new Vector2(100f, 100f), System.Guid.Empty, candidates);
        candidates.Should().ContainSingle().Which.Should().Be(h.FirstNetworkId);
    }

    [Fact]
    public void CollectAutoPickupCandidates_DropperStandingOnItsOwnDrop_SkipsItButOthersCollectIt()
    {
        Harness h = new();
        System.Guid dropper = System.Guid.NewGuid();
        h.Loot.SpawnDropped(new Vector2(100f, 100f), default, new ItemSlot(StackableItemId, 1), new LootClaim(dropper, 900UL, h.Tick, 180UL * 30UL));
        h.Tick += 60;
        List<ulong> candidates = [];

        h.Walkover.Collect(new Vector2(100f, 100f), dropper, candidates);
        candidates.Should().BeEmpty("a player must not suck the item they just threw away straight back into the bag");

        h.Walkover.Collect(new Vector2(100f, 100f), System.Guid.NewGuid(), candidates);
        candidates.Should().ContainSingle().Which.Should().Be(h.FirstNetworkId);
    }

    [Fact]
    public void CollectAutoPickupCandidates_DropperWalksAwayAndBack_CollectsItsDropAgain()
    {
        Harness h = new();
        System.Guid dropper = System.Guid.NewGuid();
        h.Loot.SpawnDropped(new Vector2(100f, 100f), default, new ItemSlot(StackableItemId, 1), new LootClaim(dropper, 900UL, h.Tick, 180UL * 30UL));
        h.Tick += 60;
        List<ulong> candidates = [];

        h.Walkover.Collect(new Vector2(140f, 100f), dropper, candidates);
        h.Walkover.Collect(new Vector2(100f, 100f), dropper, candidates);
        candidates.Should().BeEmpty("40 px is not far enough to re-arm auto-collect");

        h.Walkover.Collect(new Vector2(200f, 100f), dropper, candidates);
        h.Walkover.Collect(new Vector2(100f, 100f), dropper, candidates);
        candidates.Should().ContainSingle().Which.Should().Be(h.FirstNetworkId);
    }

    [Fact]
    public void SpawnDropped_WithProtection_NeverMergesAndIsReservedForTheDropper()
    {
        Harness h = new();
        System.Guid dropper = System.Guid.NewGuid();
        h.Loot.Spawn(new Vector2(100f, 100f), new ItemSlot(StackableItemId, 3));

        h.Loot.SpawnDropped(new Vector2(110f, 100f), default, new ItemSlot(StackableItemId, 2), new LootClaim(dropper, 900UL, h.Tick + (60UL * 30UL), 180UL * 30UL));

        h.Book.Count.Should().Be(2, "a reserved drop must not slip its protection by merging into a public stack");
        h.Book.TryGet(h.FirstNetworkId + 1UL, out GroundDrop dropped).Should().BeTrue();
        dropped.CanBePickedUpBy(System.Guid.NewGuid(), h.Tick + (60UL * 30UL) - 1UL).Should().BeFalse();
        dropped.CanBePickedUpBy(System.Guid.NewGuid(), h.Tick + (60UL * 30UL)).Should().BeTrue();
        dropped.DroppedBy.Should().Be(dropper);
    }

    [Fact]
    public void ForgetDeadStacks_AfterEntityDespawned_ForgetsTheStack()
    {
        Harness h = new();
        h.Loot.Spawn(new Vector2(100f, 100f), new ItemSlot(StackableItemId, 1));
        h.Simulation.TryGetEntityByNetworkId(h.FirstNetworkId, out Carbon.Simulation.ECS.Entity entity).Should().BeTrue();

        h.Simulation.DespawnEntity(entity);
        h.Book.ForgetDeadStacks();

        h.Book.Count.Should().Be(0);
    }

    [Theory]
    [InlineData(10, 90, 900UL)] // audit MAGIC-1: config seconds at the world's own tick rate, not 120 s at 30 Hz
    [InlineData(30, 180, 5400UL)] // the shipped economy.json at 30 Hz: 180 s, which the old constant cut to 120 s
    [InlineData(20, 45, 900UL)]
    public void Spawn_UnclaimedStack_LivesTheConfiguredLifetimeAtTheWorldsTickRate(int tickRate, int lifetimeSeconds, ulong expectedTicks)
    {
        Harness h = new(tickRate, EconomyWithLootLifetime(lifetimeSeconds));

        h.Loot.Spawn(new Vector2(100f, 100f), new ItemSlot(StackableItemId, 3));

        h.Book.TryGet(h.FirstNetworkId, out GroundDrop entry).Should().BeTrue();
        entry.LifetimeTicks.Should().Be(expectedTicks, "groundLoot.killLootLifetimeSeconds × tick rate");
        h.DespawnAtTick(h.FirstNetworkId).Should().Be(h.Tick + expectedTicks, "the entity expires when its entry does");
    }

    [Fact]
    public void Spawn_NoEconomyLoaded_FallsBackToTheDefaultLifetimeAtTheWorldsTickRate()
    {
        Harness h = new(tickRate: 10, economy: null);

        h.Loot.Spawn(new Vector2(100f, 100f), new ItemSlot(StackableItemId, 3));

        h.DespawnAtTick(h.FirstNetworkId).Should().Be(h.Tick + (180UL * 10UL), "the GroundLootConfig default (180 s) at 10 Hz");
    }

    [Fact]
    public void Spawn_MergeIntoAStack_RefreshesItsExpiryToTheConfiguredLifetime()
    {
        Harness h = new(tickRate: 10, EconomyWithLootLifetime(90));
        h.Loot.Spawn(new Vector2(100f, 100f), new ItemSlot(StackableItemId, 3));
        h.Tick += 400UL;

        h.Loot.Spawn(new Vector2(110f, 100f), new ItemSlot(StackableItemId, 2));

        h.DespawnAtTick(h.FirstNetworkId).Should().Be(h.Tick + 900UL, "a top-up restarts the stack's lifetime");
    }

    [Fact]
    public void Spawn_RulesChangeAfterAReload_NewStacksUseTheNewLifetime()
    {
        Harness h = new(tickRate: 10, EconomyWithLootLifetime(90));
        h.Loot.Spawn(new Vector2(100f, 100f), new ItemSlot(StackableItemId, 1));
        h.Tables.SwapEconomy(EconomyWithLootLifetime(30));

        h.Loot.Spawn(new Vector2(400f, 100f), new ItemSlot(StackableItemId, 1));

        h.DespawnAtTick(h.FirstNetworkId + 1UL).Should().Be(h.Tick + 300UL, "the lifetime is read when the stack spawns");
    }

    // The shipped economy with another lifetime for kill loot.
    private static GameEconomy EconomyWithLootLifetime(int seconds)
    {
        string directory = GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!;
        string Read(string name) => File.ReadAllText(Path.Combine(directory, name));
        JsonNode economy = JsonNode.Parse(Read("economy.json"), documentOptions: new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true })!;
        economy["groundLoot"]!["killLootLifetimeSeconds"] = seconds;
        economy["groundLoot"]!["ownerProtectionSeconds"] = 0;
        return GameEconomy.Load(ShippedDocuments.With(("economy.json", economy.ToJsonString())));
    }

    private sealed class Harness
    {
        private readonly NetworkIds _ids = new(5000UL);

        public Harness()
            : this(tickRate: 30, economy: null)
        {
        }

        public Harness(int tickRate, GameEconomy? economy)
        {
            ItemRules rules = ItemRules.LoadShippedDefaults();
            this.Simulation = new WorldSimulation(tickRate);
            this.Tables = TestTables.Of(rules, economy);
            GroundLootRig loot = new(this.Simulation, this.Tables, _ids, this.Clock, onStackChanged: this.ChangedStacks.Add);
            this.Loot = loot.Drops;
            this.Book = loot.Book;
            this.Walkover = loot.Walkover;
        }

        public WorldTables Tables { get; }

        public WorldSimulation Simulation { get; }

        public GroundLootService Loot { get; }

        public GroundLootBook Book { get; }

        public GroundLootWalkover Walkover { get; }

        public WorldTickClock Clock { get; } = TestClock.At(100UL);

        public ulong Tick
        {
            get => this.Clock.CurrentTick;
            set => this.Clock.WindTo(value);
        }

        public ulong FirstNetworkId => 5001UL;

        public List<ulong> ChangedStacks { get; } = [];

        public ulong DespawnAtTick(ulong networkId)
        {
            this.Simulation.TryGetEntityByNetworkId(networkId, out Entity entity).Should().BeTrue();
            return this.Simulation.Entities.GetComponent<LootDropComponent>(entity).DespawnAtTick;
        }
    }
}
