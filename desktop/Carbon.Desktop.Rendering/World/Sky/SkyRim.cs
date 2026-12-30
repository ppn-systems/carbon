// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.World.Sky.Islands;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Sky;

/// <summary>Reads the edge of an island from the tiles of the world.</summary>
internal static class SkyRim
{
    /// <summary>Returns whether tile (x, y) is land that ends above the open sky, and how.</summary>
    public static bool TryAt(ChunkWorld2D world, int x, int y, out RimTile rim)
    {
        rim = default;
        if (!TryShape(world, x, y, out RimShape shape, out BiomeKind biome))
        {
            return false;
        }

        rim = new RimTile(x, y, shape, biome, !Joins(world, x - 1, y), !Joins(world, x + 1, y));
        return true;
    }

    private static bool Joins(ChunkWorld2D world, int x, int y) =>
        TryShape(world, x, y - 1, out _, out _) || TryShape(world, x, y, out _, out _) || TryShape(world, x, y + 1, out _, out _);

    // The terrain chamfers an outer corner of a ledge that goes on to the north; the sky follows the same rule.
    private static bool TryShape(ChunkWorld2D world, int x, int y, out RimShape shape, out BiomeKind biome)
    {
        shape = RimShape.Straight;
        MapTile tile = world.Ground.PeekTile(x, y);
        biome = tile.Biome;
        if (biome is BiomeKind.SkyAbyss or BiomeKind.DeepOcean || world.Ground.PeekTile(x, y + 1).Biome != BiomeKind.SkyAbyss)
        {
            return false;
        }

        if (world.Ground.PeekTile(x, y - 1).HeightLevel == tile.HeightLevel)
        {
            bool east = world.Ground.PeekTile(x + 1, y).HeightLevel < tile.HeightLevel;
            bool west = world.Ground.PeekTile(x - 1, y).HeightLevel < tile.HeightLevel;
            shape = east == west ? RimShape.Straight : east ? RimShape.SlopeEast : RimShape.SlopeWest;
        }

        return true;
    }
}
