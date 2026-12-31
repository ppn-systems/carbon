// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.World.Sky.Islands;
using Carbon.Maps.Biomes;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Sky.Motes;

/// <summary>
/// Finds the waterfalls that begin in a chunk: neighbouring water tiles above the sky, slanted or not, make one fall,
/// which the chunk of its westmost tile keeps whole.
/// </summary>
internal static class FallBaker
{
    // No fall is wider; a lake's whole south shore would still end here.
    public const int Widest = 24;

    public static void Bake(ChunkSky sky, ChunkWorld2D world, float cell, float tileSize)
    {
        ArgumentNullException.ThrowIfNull(sky);
        sky.FallColumns.Clear();
        sky.Falls.Clear();
        foreach (RimTile rim in sky.Rim)
        {
            if (IsWater(world, in rim) && !TryNext(world, rim.X - 1, rim.Y, out _))
            {
                Collect(sky, world, rim, cell, tileSize);
            }
        }
    }

    private static void Collect(ChunkSky sky, ChunkWorld2D world, RimTile rim, float cell, float tileSize)
    {
        int first = sky.FallColumns.Count;
        for (int tile = 0; tile < Widest; tile++)
        {
            int end = SkyView.FirstCell((rim.X + 1) * tileSize, cell);
            for (int column = SkyView.FirstCell(rim.X * tileSize, cell); column < end; column++)
            {
                sky.FallColumns.Add(new FallColumn(column, rim.LipRow(column, cell, tileSize)));
            }

            if (!TryNext(world, rim.X + 1, rim.Y, out rim))
            {
                break;
            }
        }

        sky.Falls.Add(new Fall(first, sky.FallColumns.Count - first));
    }

    // The water tile of the rim in the next column: level, or a step up or down a slant.
    private static bool TryNext(ChunkWorld2D world, int x, int y, out RimTile next)
    {
        for (int dy = -1; dy <= 1; dy++)
        {
            if (SkyRim.TryAt(world, x, y + dy, out next) && IsWater(world, in next))
            {
                return true;
            }
        }

        next = default;
        return false;
    }

    private static bool IsWater(ChunkWorld2D world, in RimTile rim) =>
        world.Ground.PeekTile(rim.X, rim.Y).Biome == BiomeKind.ShallowWater;
}
