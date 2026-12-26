// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Inventory;
using Carbon.Items.Catalog;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Treasure;
using Carbon.Economy;
using Carbon.Economy.Treasure;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>What is thrown to the ground lies where one could step: never in rock, behind a wall or below a cliff (prompt 327).</summary>
public sealed class LootLiesWhereOneCouldStepTests
{
    private const int Home = 8;
    private const float TileSize = 32f;

    // The middle of the body's tile and a step inside each of its edges and corners.
    private static readonly Vector2[] s_bodies =
    [
        At(16f, 16f), At(0.5f, 16f), At(31.5f, 16f), At(16f, 0.5f), At(16f, 31.5f),
        At(0.5f, 0.5f), At(31.5f, 0.5f), At(0.5f, 31.5f), At(31.5f, 31.5f),
    ];

    [Theory]
    [InlineData("rock")]
    [InlineData("wall")]
    [InlineData("cliff")]
    public void No_loot_lies_where_the_dead_could_not_have_stepped(string beside)
    {
        Scene scene = new();
        scene.Close(beside);

        for (int kill = 0; kill < s_bodies.Length * 8; kill++)
        {
            Vector2 body = s_bodies[kill % s_bodies.Length];
            scene.Tick = 1_000UL + (ulong)kill;
            _ = scene.Commerce.TryRollLoot(scene.Killer, "death_knight", 20, (ulong)kill, body);
            for (int bonus = 1; bonus <= 3; bonus++)
            {
                _ = scene.Commerce.TryRollLoot(scene.Killer, "slime", 20, (ulong)kill, body, bonusRoll: bonus);
            }

            scene.Commerce.DropDefenceReward(scene.Killer, 20, (ulong)kill, body);
        }

        scene.Lying().Should().NotBeEmpty().And.OnlyContain(at => IsHome(at));
    }

    [Theory]
    [InlineData("rock")]
    [InlineData("wall")]
    public void No_treasure_and_no_map_lies_where_one_could_not_step(string beside)
    {
        Scene scene = new();
        scene.Close(beside);
        TreasureDrop[] drops = [.. System.Linq.Enumerable.Repeat(new TreasureDrop(scene.ItemId, 1), 8)];

        foreach (Vector2 body in s_bodies)
        {
            scene.Treasure.DropPrizeLocked(body, drops, 50L, scene.Killer.Session.CharacterId, 900UL);
            scene.Treasure.DropKillMapLocked(scene.ItemId, body, scene.Killer.Session.CharacterId, 900UL);
            scene.Treasure.DropMapLocked(scene.ItemId, body, scene.Killer.Session.CharacterId, 900UL);
        }

        scene.Lying().Should().HaveCount(s_bodies.Length * 11).And.OnlyContain(at => IsHome(at));
    }

    [Fact]
    public void A_stack_thrown_out_of_the_bag_at_a_wall_lies_at_the_feet()
    {
        Scene scene = new();
        scene.Close("wall");
        scene.Killer.Inventory.SetSlot(0, new ItemSlot(scene.ItemId, 1));

        _ = scene.Inventory.Drop(scene.Killer, 0, 1, At(16f, 16f), []).Should().Be(Carbon.Contracts.Common.OpStatus.Ok);

        scene.Lying().Should().Equal(At(16f, 16f));
    }

    [Fact]
    public void The_reward_at_a_guard_post_keeps_its_places()
    {
        Scene scene = new();
        scene.Stand(StructureKind.GuardPost);
        Vector2 post = At(16f, 16f);

        scene.Commerce.DropDefenceReward(scene.Killer, 20, 1UL, post);

        scene.Lying().Should().Contain(post + new Vector2(0f, -14f), "the gold is thrown inside the post's own tile")
            .And.OnlyHaveUniqueItems();
    }

    [Fact]
    public void On_open_ground_every_place_is_as_before()
    {
        Scene scene = new();
        Vector2 body = At(16f, 16f);
        scene.Killer.Inventory.SetSlot(0, new ItemSlot(scene.ItemId, 1));

        _ = scene.Inventory.Drop(scene.Killer, 0, 1, body, []);
        scene.Treasure.DropKillMapLocked(scene.ItemId, body, scene.Killer.Session.CharacterId, 900UL);
        scene.Treasure.DropPrizeLocked(body, [new TreasureDrop(scene.ItemId, 1)], 5L, scene.Killer.Session.CharacterId, 900UL);

        scene.Lying().Should().Equal(body + new Vector2(28f, 6f), body + new Vector2(-10f, 8f), body + new Vector2(18f, 0f), body);
    }

    private static Vector2 At(float x, float y) => new((Home * TileSize) + x, (Home * TileSize) + y);

    private static bool IsHome(Vector2 at) => (int)MathF.Floor(at.X / TileSize) == Home && (int)MathF.Floor(at.Y / TileSize) == Home;

    // Open ground of one height, and a killer on it.
    private sealed class Scene
    {
        private readonly NetworkIds _ids = new(5_000UL);
        private readonly WorldTickClock _clock = TestClock.At(1_000UL);
        private readonly WorldSimulation _simulation = new();
        private readonly ChunkWorld2D _world = new(new ProceduralWorldGenerator(42UL), tileSize: TileSize);

        public Scene()
        {
            _ = _world.Chunks.GetOrCreate(0, 0).Props.RemoveAll(static _ => true);
            for (int y = Home - 3; y <= Home + 3; y++)
            {
                for (int x = Home - 3; x <= Home + 3; x++)
                {
                    this.Lay(x, y, solid: false, height: 1);
                }
            }

            GameEconomy economy = KillLootPickupTests.AlwaysGoldEconomy;
            WorldTables tables = TestTables.Of(economy.ItemRules, economy);
            this.ItemId = economy.ItemRules.ItemCatalog.TryGetByCode("stone_chunk", out ItemCatalogEntry? item) ? item.Id : 0U;
            GroundLootRig loot = new(_simulation, tables, _ids, _clock, _world);
            this.Commerce = new EconomyService(
                TestGameplayEntropy.Create(42UL), 30, tables, _clock, loot.Drops, new BagReplicator(new OutboundTickBuffer()));
            this.Treasure = new TreasureLoot(loot.Drops, tables, _clock, 30);
            this.Inventory = new InventoryService(
                _simulation, new BuildingGrid(TestStructures.Shipped, PieceListeners.None), TileSize, TestGameplayEntropy.Create(1UL), tables, _clock,
                (_, _, _) => false, loot.Drops, _ => { }, 30);
            ConnectedPlayerSession session = new(1UL, Guid.NewGuid(), Guid.NewGuid(), "Killer", 900UL, 0, 0);
            CharacterRecord character = new(session.CharacterId, session.AccountId, "Killer", 1, default, 0f, 0f, 100f, 100f, 0, [], DateTimeOffset.UnixEpoch);
            this.Killer = new PlayerState(
                session, _simulation.SpawnNetworkEntity(900UL, At(16f, 16f), 7f), character, new InventoryContainer(PlayerInventoryLayout.TotalCapacity));
        }

        public uint ItemId { get; }

        public PlayerState Killer { get; }

        public EconomyService Commerce { get; }

        public TreasureLoot Treasure { get; }

        public InventoryService Inventory { get; }

        public ulong Tick
        {
            set => _clock.WindTo(value);
        }

        public void Stand(StructureKind piece) => _world.Buildings.ForcePlaceStructure(Home, Home, piece);

        // Closes all eight tiles around the body's.
        public void Close(string beside)
        {
            for (int y = Home - 1; y <= Home + 1; y++)
            {
                for (int x = Home - 1; x <= Home + 1; x++)
                {
                    if (x == Home && y == Home)
                    {
                        continue;
                    }

                    if (beside == "wall")
                    {
                        _world.Buildings.ForcePlaceStructure(x, y, StructureKind.StoneWall);
                    }
                    else
                    {
                        this.Lay(x, y, solid: beside == "rock", height: beside == "cliff" ? (byte)0 : (byte)1);
                    }
                }
            }
        }

        /// <summary>Where everything on the ground lies, in the order it was dropped.</summary>
        public List<Vector2> Lying()
        {
            List<Vector2> places = [];
            for (ulong id = 5_001UL; id <= _ids.Last; id++)
            {
                if (_simulation.TryGetEntityByNetworkId(id, out Entity entity))
                {
                    places.Add(_simulation.Entities.GetTransform(entity).Position);
                }
            }

            return places;
        }

        private void Lay(int x, int y, bool solid, byte height) =>
            _world.LayTile(x, y, new MapTile(BiomeKind.LushPlains, 0.4f, 0.5f, 0.5f, solid, 0, height));
    }
}
