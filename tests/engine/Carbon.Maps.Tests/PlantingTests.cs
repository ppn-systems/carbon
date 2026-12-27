// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Maps.Chunks.S2C;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Networking;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>
/// ADR-040 D1: a sapling planted on natural ground grows into the biome's tree like any other tree; water, rock and
/// occupied tiles are refused; a dug-up stump's tile can be planted again; planted trees are saved and sent to clients.
/// </summary>
public sealed class PlantingTests
{
    private const ulong Seed = 42UL;
    private const int TickRate = 10;

    private static readonly PropRegrowthRules s_rules = PropRegrowthRules.LoadFromJson(
        """{ "spawnForage": { "respawnSeconds": 45 }, "blockedRetrySeconds": 5, "regrowSeconds": {}, """ + PropRegrowthTests.TreesJson + "}");

    [Fact]
    public void TryPlantTree_OpenGround_PlantsASaplingThatGrowsIntoTheBiomeTree()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(Seed));
        (int x, int y, BiomeKind biome) = FindOpenGround(world);
        Assert.True(BiomePropTables.TryGetPlantedTree(biome, out PropRule tree));

        Assert.Equal(PlantOutcome.Planted, world.PropEdits.Trees.TryPlantTree(x, y, s_rules, currentTick: 0UL, TickRate, out MapProp sapling));

        Assert.Equal(tree.Type, sapling.Type);
        Assert.Equal(TreeGrowthStage.Sapling, sapling.GrowthStage);
        Assert.True(world.Props.TryGetPropAt(x, y, out MapProp onTile));
        Assert.Equal(sapling, onTile);
        Assert.True(world.Props.HasGrowingTreeAt(x, y), "a sapling blocks building");

        ulong young = s_rules.Trees.StageTicks(TreeGrowthStage.Sapling, TickRate);
        ulong mature = young + s_rules.Trees.StageTicks(TreeGrowthStage.Young, TickRate);
        Assert.Equal(1, world.PropEdits.Regrowth.ProcessPropRespawns(young, s_rules, TickRate, null, null, null));
        Assert.Equal(1, world.PropEdits.Regrowth.ProcessPropRespawns(mature, s_rules, TickRate, null, null, null));
        Assert.True(world.Props.TryGetPropAt(x, y, out MapProp grown));
        Assert.Equal(TreeGrowthStage.Mature, grown.GrowthStage);
        Assert.Equal(MapProp.BaselineDestructibility(tree.Type), grown.Destructibility);
        Assert.True(grown.HasCollision, "a planted tree grows into a full tree");
    }

    [Fact]
    public void TryPlantTree_Water_IsUnsuitableGround()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(Seed));
        (int x, int y) = FindTile(world, (tile, _) => tile.Biome is BiomeKind.ShallowWater or BiomeKind.DeepOcean);

        Assert.Equal(PlantOutcome.UnsuitableGround, world.PropEdits.Trees.TryPlantTree(x, y, s_rules, 0UL, TickRate, out _));
        Assert.False(world.Props.TryGetPropAt(x, y, out _));
    }

    [Fact]
    public void TryPlantTree_TileWithAStructureOrAnotherProp_IsOccupied()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(Seed));
        (int x, int y, BiomeKind biome) = FindOpenGround(world);
        world.Buildings.ForcePlaceStructure(x, y, StructureKind.WoodFloor);
        (int bx, int by) = FindTile(world, (_, prop) => prop is { Type: MapPropKind.Boulder });

        Assert.Equal(PlantOutcome.Occupied, world.PropEdits.Trees.TryPlantTree(x, y, s_rules, 0UL, TickRate, out _));
        Assert.Equal(PlantOutcome.Occupied, world.PropEdits.Trees.TryPlantTree(bx, by, s_rules, 0UL, TickRate, out _));
    }

    [Fact]
    public void TryPlantTree_DugUpStumpTile_PlantsTheTreeThatStoodThere()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(Seed));
        (int x, int y) = FindTile(world, (_, prop) => prop is { } p && MapProp.IsTree(p.Type));
        Assert.True(world.Props.TryGetPropAt(x, y, out MapProp tree));
        Assert.True(world.PropEdits.Trees.TrySetTreeStageAt(x, y, TreeGrowthStage.Stump, s_rules.Trees.StateOf(tree.Type, TreeGrowthStage.Stump), 100UL, out _));
        Assert.Equal(PlantOutcome.Occupied, world.PropEdits.Trees.TryPlantTree(x, y, s_rules, 0UL, TickRate, out _));
        Assert.True(world.PropEdits.Strikes.TryDamagePropAt(x, y, float.MaxValue, byte.MaxValue, 0UL, out MapProp dug));
        Assert.True(world.PropEdits.Trees.TrySetTreeStageAt(x, y, TreeGrowthStage.Stump, dug.Destructibility, 0UL, out _));

        Assert.Equal(PlantOutcome.Planted, world.PropEdits.Trees.TryPlantTree(x, y, s_rules, 0UL, TickRate, out MapProp sapling));

        Assert.Equal(tree.Type, sapling.Type);
        Assert.Equal(TreeGrowthStage.Sapling, sapling.GrowthStage);
        Assert.False(sapling.Destructibility.IsDestroyed);
    }

    [Fact]
    public void SerializeDeserialize_PlantedSapling_IsBackAfterARestartAndKeepsGrowing()
    {
        ChunkWorld2D source = new(new ProceduralWorldGenerator(Seed));
        (int x, int y, _) = FindOpenGround(source);
        Assert.Equal(PlantOutcome.Planted, source.PropEdits.Trees.TryPlantTree(x, y, s_rules, 0UL, TickRate, out MapProp sapling));
        Assert.True(source.TryGetDelta(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y), out ChunkDelta? delta));

        ChunkWorld2D world = new(new ProceduralWorldGenerator(Seed));
        world.ImportDelta(ChunkDelta.Deserialize(delta!.Serialize(currentTick: 0UL), currentTick: 0UL, TestStructures.Shipped));

        Assert.True(world.Props.TryGetPropAt(x, y, out MapProp reloaded));
        Assert.Equal(sapling, reloaded);
        Assert.Equal(1, world.PropEdits.Regrowth.ProcessPropRespawns(s_rules.Trees.StageTicks(TreeGrowthStage.Sapling, TickRate), s_rules, TickRate, null, null, null));
        Assert.True(world.Props.TryGetPropAt(x, y, out MapProp young));
        Assert.Equal(TreeGrowthStage.Young, young.GrowthStage);
    }

    [Fact]
    public void ChunkDeltaPacketMapper_PlantedSapling_ReachesTheClient()
    {
        ChunkWorld2D server = new(new ProceduralWorldGenerator(Seed));
        (int x, int y, _) = FindOpenGround(server);
        Assert.Equal(PlantOutcome.Planted, server.PropEdits.Trees.TryPlantTree(x, y, s_rules, 0UL, TickRate, out MapProp sapling));
        Assert.True(server.TryGetDelta(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y), out ChunkDelta? delta));
        using MapChunkDelta packet = SentChunk.Of(delta!);
        using MapChunkDelta received = MapChunkDelta.Deserialize(packet.Serialize());

        ChunkWorld2D client = new(new ProceduralWorldGenerator(Seed));
        client.ImportDelta(ChunkDeltaPacketMapper.FromPacket(received, TestStructures.Shipped));

        Assert.True(client.Props.TryGetPropAt(x, y, out MapProp seen));
        Assert.Equal(sapling.Type, seen.Type);
        Assert.Equal(TreeGrowthStage.Sapling, seen.GrowthStage);
        Assert.Equal(sapling.WorldPosition, seen.WorldPosition);
    }

    [Fact]
    public void TrySetPropStateAt_PlantedSaplingOnLoadedOpenClientGround_CreatesPlantedSapling()
    {
        ChunkWorld2D server = new(new ProceduralWorldGenerator(Seed));
        ChunkWorld2D client = new(new ProceduralWorldGenerator(Seed));
        (int x, int y, _) = FindOpenGround(server);
        _ = client.Chunks.GetOrCreate(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y));

        Assert.Equal(PlantOutcome.Planted, server.PropEdits.Trees.TryPlantTree(x, y, s_rules, 0UL, TickRate, out MapProp sapling));
        Assert.True(client.PropEdits.Received.TrySetPropStateAt(
            x,
            y,
            sapling.Destructibility.CurrentDurability,
            isDestroyed: false,
            TreeGrowthStage.Sapling,
            out MapProp previous,
            out MapProp updated));

        Assert.Equal(MapPropKind.None, previous.Type);
        Assert.Equal(sapling.Type, updated.Type);
        Assert.Equal(TreeGrowthStage.Sapling, updated.GrowthStage);
        Assert.False(updated.Destructibility.IsDestroyed);
        Assert.True(client.Props.TryGetPropAt(x, y, out MapProp clientProp));
        Assert.Equal(TreeGrowthStage.Sapling, clientProp.GrowthStage);
    }

    private static (int X, int Y, BiomeKind Biome) FindOpenGround(ChunkWorld2D world)
    {
        (int x, int y) = FindTile(world, (tile, prop) =>
            prop is null && !tile.IsSolid && tile.Biome is not (BiomeKind.ShallowWater or BiomeKind.DeepOcean) &&
            BiomePropTables.TryGetPlantedTree(tile.Biome, out _));
        return (x, y, world.Chunks.LoadTile(x, y).Biome);
    }

    private static (int X, int Y) FindTile(ChunkWorld2D world, Func<MapTile, MapProp?, bool> match)
    {
        for (int cy = -3; cy <= 3; cy++)
        {
            for (int cx = -3; cx <= 3; cx++)
            {
                Chunk2D chunk = world.Chunks.GetOrCreate(cx, cy);
                for (int ly = 0; ly < Chunk2D.Size; ly++)
                {
                    for (int lx = 0; lx < Chunk2D.Size; lx++)
                    {
                        int index = chunk.Props.FindIndexAt(lx, ly);
                        MapProp? prop = index >= 0 ? chunk.Props[index] : null;
                        int x = (cx * Chunk2D.Size) + lx;
                        int y = (cy * Chunk2D.Size) + ly;
                        if (!world.Buildings.TryGetStructure(x, y, out _) && match(chunk.GetTile(lx, ly), prop))
                        {
                            return (x, y);
                        }
                    }
                }
            }
        }

        throw new InvalidOperationException("no matching tile near the origin");
    }
}
