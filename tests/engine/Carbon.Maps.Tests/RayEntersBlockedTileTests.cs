// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Physics.Raycast;
using Carbon.Physics.Shapes;
using Carbon.Testing;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>ADR-144: a blocked tile the walk enters always ends the ray.</summary>
public sealed class RayEntersBlockedTileTests
{
    // Rays aimed past a tile corner: the walk steps into the tile, and the box test of that tile misses by rounding.
    [Theory]
    [InlineData(21.5f, 13.5f, 96f, 160f, 2, 5, 164.3548f)]
    [InlineData(26.5f, 28.5f, 128f, 128f, 3, 4, 142.1355f)]
    [InlineData(27.5f, 2.5f, 128f, 128f, 3, 4, 160.78091f)]
    [InlineData(7.5f, 11.5f, 128f, 64f, 3, 2, 131.4401f)]
    [InlineData(31.5f, 28.5f, 160f, 64f, 4, 2, 133.31354f)]
    public void Raycast_IntoAWallItsBoxTestMisses_HitsWhereTheWalkEnteredIt(
        float originX, float originY, float aimX, float aimY, int wallX, int wallY, float entered)
    {
        ChunkWorld2D world = Plain();
        world.Buildings.ForcePlaceStructure(wallX, wallY, StructureKind.StoneWall);
        Vector2 origin = new(originX, originY);
        Ray2D ray = new(origin, new Vector2(aimX, aimY) - origin, 400f);

        Assert.True(world.Raycast(in ray, out RaycastHit2D hit));
        Assert.Equal(entered, hit.Distance, 0.01f);
    }

    private static ChunkWorld2D Plain()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(42UL), tileSize: 32f);
        _ = world.GetOrCreateChunk(0, 0).RemoveProps(static _ => true);
        for (int y = 0; y < Chunk2D.Size; y++)
        {
            for (int x = 0; x < Chunk2D.Size; x++)
            {
                world.LayTile(x, y, new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, false, 0, 0));
            }
        }

        return world;
    }
}
