// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Host.Tests;
using System;
using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Session;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using FluentAssertions;
using Xunit;
using Carbon.Testing;

namespace Carbon.Desktop.Tests;

/// <summary>
/// ADR-094 D5: the client session and the server world sail the same voyage from the same inputs, tick for tick, so the
/// server never has a position to correct.
/// </summary>
public sealed class BoatVoyageTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private const ulong Conn = 1UL;
    private const ulong Seed = 42UL;
    private const float Tile = 32f;
    private const int LakeX = 1200;
    private const int LakeY = -6000;

    [Theory]
    [InlineData(403U)]
    [InlineData(404U)]
    public async Task AVoyageThatStartsTurnsChangesSlotAndLands_IsPredictedExactly(uint boat)
    {
        AuthoritativeWorld server = TestWorld.Create(new TestSinks(), d => d with
        {
            WorldSeed = Seed,
            TileSize = Tile,
            Frequency = ProceduralWorldGenerator.DefaultFrequency,
        });
        MultiplayerSession client = new(new ServerOptions(), new PathOptions());
        await using ConfiguredAsyncDisposable scope = client.ConfigureAwait(false);
        ChunkWorld2D map = new(new ProceduralWorldGenerator(Seed), Tile);
        Lay(server.Chunks);
        Lay(map);

        Vector2 start = new((LakeX - 12) * Tile, (LakeY + 0.5f) * Tile);
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        bag.SetSlot(0, new ItemSlot(boat, 1, InstanceId: 1, Durability: 100f));
        bag.SetSlot(1, new ItemSlot(3U, 1, InstanceId: 2, Durability: 100f));
        _ = server.TryEnterWorld(Conn, new CharacterRecord(
            Guid.NewGuid(), Guid.NewGuid(), "Sailor", 100UL, default, start.X, start.Y, 100f, 100f, 0,
            InventoryBinaryCodec.Serialize(bag), DateTimeOffset.UnixEpoch));
        server.Players.TryGetByConnection(Conn, out PlayerState? state).Should().BeTrue();
        state!.IsGodMode = true; // sea creatures would slow the sailor, which this test does not replicate

        WorldSimulation sim = new(tickRate: 30) { WorldPhysics = map.Physics };
        Entity player = sim.SpawnEntity(start, radius: 7f);
        sim.Entities.SetVelocity(player, new Velocity2D(0f, 0f, 5f));
        ReplicatedWorld world = (ReplicatedWorld)typeof(MultiplayerSession).GetField("_world", Private)!.GetValue(client)!;
        world.Simulation = sim;
        world.ChunkWorld = map;
        ((LocalAvatar)typeof(MultiplayerSession).GetField("_avatar", Private)!.GetValue(client)!).Entity = player;
        sim.Entities.SetCollider(player, SwimmingColliders.AsSwimmer(sim.Entities.GetCollider(player)));
        client.Inventory.SetSlot(0, bag.GetSlot(0));
        client.Inventory.SetSlot(1, bag.GetSlot(1));
        client.Bag.SelectHotbarSlot(0);
        double dt = sim.Clock.DeltaTime;
        uint tick = 0U;
        float longestStride = 0f;

        void Sail(int ticks, Vector2 direction)
        {
            for (int i = 0; i < ticks; i++)
            {
                Vector2 from = server.Simulation.Entities.GetTransform(state!.Entity).Position;
                Clear(server.Simulation, state.Entity);
                server.EnqueueMoveInput(Conn, ++tick, direction, sprint: true, jump: false);
                server.StepFixedTick();
                client.Update(dt, direction, sprint: true);
                Vector2 authoritative = server.Simulation.Entities.GetTransform(state.Entity).Position;
                Vector2 predicted = sim.Entities.GetTransform(player).Position;
                Vector2.Distance(predicted, authoritative).Should().BeLessThan(0.05f, $"tick {tick} at {authoritative}");
                longestStride = MathF.Max(longestStride, Vector2.Distance(from, authoritative));
            }
        }

        void Select(byte slot)
        {
            client.Bag.SelectHotbarSlot(slot);
            server.TrySelectHotbarSlot(Conn, slot);
        }

        Sail(90, Vector2.UnitX);
        Sail(20, Vector2.UnitY);
        Sail(20, -Vector2.UnitY);
        Sail(20, Vector2.UnitX);
        Select(1);
        Sail(30, Vector2.UnitX);
        Select(0);
        Sail(30, Vector2.UnitX);
        while (server.Simulation.Entities.GetTransform(state!.Entity).Position.X > (LakeX - 24) * Tile && tick < 2000U)
        {
            Sail(1, -Vector2.UnitX);
        }

        server.Chunks.Water.GetWaterTierAt(server.Simulation.Entities.GetTransform(state!.Entity).Position)
            .Should().Be(WaterDepthTier.Dry, "the voyage ends ashore");
        longestStride.Should().BeGreaterThan(180f / 30f * 1.15f, "the boat was faster than walking on the way");
    }

    // A sea creature that bumps into the sailor pushes them, and this client replicates no creatures.
    private static void Clear(WorldSimulation simulation, Entity sailor)
    {
        foreach (int slot in simulation.Entities.GetPool<Velocity2D>().EntitySlots.ToArray())
        {
            Entity other = simulation.Entities.GetEntity(slot);
            if (other != sailor)
            {
                simulation.DespawnEntity(other);
            }
        }
    }

    // West to east: land, shore, shallows, then deeper water out to the abyss.
    private static void Lay(ChunkWorld2D world)
    {
        for (int y = LakeY - 8; y <= LakeY + 8; y++)
        {
            for (int x = LakeX - 45; x <= LakeX + 45; x++)
            {
                float depth = (x - (LakeX - 10)) switch
                {
                    < -6 => 0f,
                    < -4 => WaterDepth.MinDepth,
                    < 4 => WaterDepth.ShallowFrom + 0.01f,
                    < 10 => WaterDepth.MediumFrom + 0.01f,
                    < 16 => WaterDepth.DeepFrom + 0.01f,
                    _ => WaterDepth.AbyssFrom + 0.01f,
                };
                BiomeKind biome = depth > 0f ? WaterDepth.BiomeFor(WaterDepth.TierOf(depth)) : BiomeKind.LushPlains;
                world.LayTile(x, y, new MapTile(biome, depth > 0f ? WaterDepth.ToElevation(depth) : 0.5f, 0.5f, 0.5f, false, 0));
            }
        }
    }
}
