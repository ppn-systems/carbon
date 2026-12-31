// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.World.Sky.Motes;
using Carbon.Maps.Biomes;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Sky.Islands;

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

    private void BakeTile(ChunkSky sky, ChunkWorld2D world, in RimTile rim, float cell, float tileSize)
    {
        int first = SkyView.FirstCell(rim.X * tileSize, cell);
        int end = SkyView.FirstCell((rim.X + 1) * tileSize, cell);
        int a = rim.LipRow(first, cell, tileSize);
        int b = rim.LipRow(end - 1, cell, tileSize);
        int top = Math.Min(a, b) - RockRaster.LipAbove - 1;
        _raster.Clear(end - first, Math.Max(a, b) - top + RockShape.MaxDepth + 2);
        int limit = this.LandBelow(world, in rim, cell, tileSize) - top;
        bool water = world.Ground.PeekTile(rim.X, rim.Y).Biome == BiomeKind.ShallowWater;
        for (int column = first; column < end; column++)
        {
            int lip = rim.LipRow(column, cell, tileSize) - top;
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
        int lip = rim.LipRow(Math.Clamp(column, first, end - 1), cell, tileSize) + (int)(slope * (column - Math.Clamp(column, first, end - 1)));
        return lip + ColumnAt(in rim, column, first, end).Depth;
    }

    private int LandBelow(ChunkWorld2D world, in RimTile rim, float cell, float tileSize)
    {
        for (int k = 1; k <= Below; k++)
        {
            if (!ChunkSkySurvey.IsOpen(world, rim.X, rim.Y + k))
            {
                return (int)((rim.Y + k) * tileSize / cell);
            }
        }

        return int.MaxValue / 2;
    }
}
