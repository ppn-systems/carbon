// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>A piece takes the prop beneath it, when it is built and when its chunk is loaded again from the changes.</summary>
public sealed class PieceOnPropTests
{
    private const ulong Seed = 1337UL;

    [Fact]
    public void PlaceStructure_OnADestructibleProp_TakesThePropNowAndAfterALoad()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(Seed, structures: TestStructures.Shipped), 32f);
        (int chunkX, int chunkY, MapProp prop) = FirstDestructibleProp(world);
        int tileX = (chunkX * Chunk2D.Size) + prop.LocalTileX;
        int tileY = (chunkY * Chunk2D.Size) + prop.LocalTileY;

        world.Buildings.ForcePlaceStructure(tileX, tileY, StructureKind.WoodFloor);

        world.Props.TryGetPropAt(tileX, tileY, out MapProp built).Should().BeTrue();
        built.Destructibility.IsDestroyed.Should().BeTrue();

        ChunkWorld2D restored = new(new ProceduralWorldGenerator(Seed, structures: TestStructures.Shipped), 32f);
        foreach (ChunkDelta delta in world.Deltas)
        {
            restored.ImportDelta(ChunkDelta.Deserialize(delta.Serialize(currentTick: 0), currentTick: 0, TestStructures.Shipped));
        }

        _ = restored.Chunks.GetOrCreate(chunkX, chunkY);
        restored.Props.TryGetPropAt(tileX, tileY, out MapProp loaded).Should().BeTrue();
        loaded.Destructibility.IsDestroyed.Should().BeTrue();
    }

    private static (int ChunkX, int ChunkY, MapProp Prop) FirstDestructibleProp(ChunkWorld2D world)
    {
        for (int chunkX = 0; ; chunkX++)
        {
            foreach (MapProp prop in world.Chunks.GetOrCreate(chunkX, 0).Props.Where(p => p.Destructibility.IsDestructible && !p.Destructibility.IsDestroyed))
            {
                return (chunkX, 0, prop);
            }
        }
    }
}
