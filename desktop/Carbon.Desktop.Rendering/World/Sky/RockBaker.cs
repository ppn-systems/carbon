// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Biomes;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Sky;

/// <summary>Makes the rock of a chunk's rim once, as rectangles of art pixels.</summary>
internal sealed class RockBaker
{
    // Rows of tiles below a rim that may hold land the rock must stop above.
    private const int Below = 3;

    private readonly ToneRaster _raster = new();

    public void Bake(ChunkSky sky, ChunkWorld2D world, float cell, float tileSize)
    {
        ArgumentNullException.ThrowIfNull(sky);
        sky.Rock.Clear();
        sky.Hangings.Clear();
        foreach (RimTile rim in sky.Rim)
        {
            this.BakeTile(sky, world, in rim, cell, tileSize);
        }
    }

    /// <summary>Returns the first art pixel column whose centre lies at or past a world coordinate.</summary>
    public static int FirstColumn(float world, float cell) => (int)MathF.Ceiling((world / cell) - 0.5f);

    public static int LipRow(in RimTile rim, int column, float cell, float tileSize) =>
        (int)MathF.Round(rim.LipAt((column + 0.5f) * cell, tileSize) / cell);

    private void BakeTile(ChunkSky sky, ChunkWorld2D world, in RimTile rim, float cell, float tileSize)
    {
        int first = FirstColumn(rim.X * tileSize, cell);
        int end = FirstColumn((rim.X + 1) * tileSize, cell);
        int a = LipRow(in rim, first, cell, tileSize);
        int b = LipRow(in rim, end - 1, cell, tileSize);
        int top = Math.Min(a, b) - RockRaster.LipAbove - 1;
        _raster.Clear(end - first, Math.Max(a, b) - top + RockShape.MaxDepth + 2);
        int limit = this.LandBelow(world, in rim, cell, tileSize) - top;
        bool water = world.PeekTileAtWorld(rim.X, rim.Y).Biome == BiomeKind.ShallowWater;
        for (int column = first; column < end; column++)
        {
            int lip = LipRow(in rim, column, cell, tileSize) - top;
            RockColumn rock = ColumnAt(in rim, column, first, end);
            int west = Bottom(in rim, column - 1, first, end, cell, tileSize) - top;
            int east = Bottom(in rim, column + 1, first, end, cell, tileSize) - top;
            RockRaster.Column(_raster, column - first, lip, column, in rock, limit, west, east);
            CrystalRaster.Column(_raster, column - first, lip, column, in rock, rim.Biome);
            if (!water)
            {
                RockRaster.Lip(_raster, column - first, lip, column, rim.Biome);
                if (lip + rock.Depth + 12 < limit)
                {
                    HangingPlacement.Add(sky.Hangings, column, lip + top, in rock, rim.Biome);
                }
            }
        }

        _raster.Extract(sky.Rock, first, top);
    }

    private static RockColumn ColumnAt(in RimTile rim, int column, int first, int end)
    {
        RockColumn rock = RockShape.At(column);
        if (rim.OpenWest)
        {
            rock = RockShape.Tapered(in rock, column - first);
        }

        return rim.OpenEast ? RockShape.Tapered(in rock, end - 1 - column) : rock;
    }

    // The row the rock of a column reaches; nothing stands past an open end of the rim.
    private static int Bottom(in RimTile rim, int column, int first, int end, float cell, float tileSize)
    {
        if ((column < first && rim.OpenWest) || (column >= end && rim.OpenEast))
        {
            return int.MinValue / 2;
        }

        float slope = rim.Shape == RimShape.SlopeEast ? -1f : rim.Shape == RimShape.SlopeWest ? 1f : 0f;
        int lip = LipRow(in rim, Math.Clamp(column, first, end - 1), cell, tileSize) + (int)(slope * (column - Math.Clamp(column, first, end - 1)));
        return lip + ColumnAt(in rim, column, first, end).Depth;
    }

    private int LandBelow(ChunkWorld2D world, in RimTile rim, float cell, float tileSize)
    {
        for (int k = 1; k <= Below; k++)
        {
            if (world.PeekTileAtWorld(rim.X, rim.Y + k).Biome != BiomeKind.SkyAbyss)
            {
                return (int)((rim.Y + k) * tileSize / cell);
            }
        }

        return int.MaxValue / 2;
    }
}
