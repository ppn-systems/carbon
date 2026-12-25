// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;
using Carbon.Testing;

namespace Carbon.Desktop.Tests;

/// <summary>A square of one kind of ground about the origin: open water at a depth, or dry plain.</summary>
internal static class FlatGround
{
    public const float Tile = 32f;

    /// <summary>Lays water <paramref name="depth"/> deep over the tiles from -<paramref name="reach"/> to <paramref name="reach"/>.</summary>
    public static ChunkWorld2D Water(float depth = 0.03f, int reach = 48) =>
        Of(new MapTile(BiomeKind.ShallowWater, WaterDepth.ToElevation(depth), 0.5f, 0.5f, false, 0), reach);

    /// <summary>Lays dry plain over the same tiles.</summary>
    public static ChunkWorld2D Plain(int reach = 48) =>
        Of(new MapTile(BiomeKind.LushPlains, 0.6f, 0.5f, 0.5f, false, 0), reach);

    private static ChunkWorld2D Of(MapTile tile, int reach)
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL), Tile);
        for (int y = -reach; y <= reach; y++)
        {
            for (int x = -reach; x <= reach; x++)
            {
                world.LayTile(x, y, in tile);
            }
        }

        return world;
    }
}
