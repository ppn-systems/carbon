// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Farming;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.World.Terrain;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Farming;

/// <summary>
/// What the soil of a plot shows beyond its baked furrows (resources/art/structures/farm_plot.cvg.json) and depends on
/// its neighbours or its water: a ragged rim where the field ends, clods, and wet earth that stops short of that rim. Allocation-free.
/// </summary>
internal static class FieldSoil
{
    /// <summary>The colour of wet earth, laid over the soil.</summary>
    public static readonly ColorRgba Wet = new(30, 20, 16, 110);

    private static readonly ColorRgba s_furrow = new(78, 48, 25, 255);
    private static readonly ColorRgba s_ridge = new(138, 95, 58, 255);
    private static readonly ColorRgba s_sheen = new(157, 183, 208, 60);

    private const uint ClodSalt = 0x50113C10u;
    private const uint RimSalt = 0x50113B1Du;
    private const uint SheenSalt = 0x501153EEu;

    private const int RimLumps = 2;

    // The part of the tile that stays wet longest, in 32nds of it.
    private const float DampInset = 6f;

    /// <summary>Draws the rim, the clods and the wet of one plot whose tile starts at <paramref name="origin"/>.</summary>
    public static void Draw(GeometryBatch batch, in FarmPlotView plot, PlotSides neighbours, Vector2 origin, float tile)
    {
        float pixel = WildPixels.Of(batch);
        float cell = FieldCell.Of(batch);
        DrawRim(batch, plot.TileX, plot.TileY, neighbours, origin, tile);
        DrawClods(batch, plot.TileX, plot.TileY, origin, tile, pixel, cell);
        if (plot.Watered)
        {
            DrawWet(batch, in plot, neighbours, origin, tile, pixel, cell);
        }
    }

    /// <summary>
    /// Draws the rim of the tile at (<paramref name="x"/>, <paramref name="y"/>) on the sides no soil goes on into: two cells
    /// wide, a whole bank of one cell and two lumps of the other colour beside it, so the edge is never straight.
    /// </summary>
    public static void DrawRim(GeometryBatch batch, int x, int y, PlotSides neighbours, Vector2 origin, float tile)
    {
        float cell = FieldCell.Of(batch);
        for (int side = 0; side < 4; side++)
        {
            if ((neighbours & (PlotSides)(1 << side)) != 0)
            {
                continue;
            }

            // North and west catch the light from the upper left, south and east lie in shade.
            bool lit = side is 0 or 3;
            ColorRgba bank = lit ? s_ridge : s_furrow;
            ColorRgba lump = lit ? s_furrow : s_ridge;
            uint hash = TerrainSurface.Hash(x, y, RimSalt + (uint)side);
            batch.FillRectangle(Stretch(side, origin, tile, 0f, tile, 0f, cell), bank);
            for (int i = 0; i < RimLumps; i++)
            {
                uint part = hash >> (i * 8);
                float length = tile * (0.28f + ((part & 7) * 0.02f));
                float from = (i * tile * 0.5f) + (((part >> 3) & 3) * cell);
                batch.FillRectangle(Stretch(side, origin, tile, from, MathF.Min(length, tile - from), cell, cell), lump);
            }
        }
    }

    // A piece of one side (north, east, south, west), this far in from the edge and inside the tile.
    private static RectangleF Stretch(int side, Vector2 origin, float tile, float from, float length, float inset, float depth) => side switch
    {
        0 => new RectangleF(origin.X + from, origin.Y + inset, length, depth),
        1 => new RectangleF(origin.X + tile - inset - depth, origin.Y + from, depth, length),
        2 => new RectangleF(origin.X + from, origin.Y + tile - inset - depth, length, depth),
        _ => new RectangleF(origin.X + inset, origin.Y + from, depth, length),
    };

    // Two to four lumps of earth, each in a quarter of its own so they never heap up.
    private static void DrawClods(GeometryBatch batch, int x, int y, Vector2 origin, float tile, float pixel, float cell)
    {
        uint hash = TerrainSurface.Hash(x, y, ClodSalt);
        int clods = 2 + (int)(hash % 3);
        for (int i = 0; i < clods; i++)
        {
            uint roll = TerrainSurface.Hash(x, y, ClodSalt + 1u + (uint)i);
            Vector2 at = Spot(roll, (i + (int)(hash >> 8)) & 3, origin, tile, pixel);
            WildPixels.Block(batch, at, 0, 0, 2, 1, (roll & 0x10000) != 0 ? s_ridge : s_furrow, cell);
        }
    }

    private static void DrawWet(
        GeometryBatch batch, in FarmPlotView plot, PlotSides neighbours, Vector2 origin, float tile, float pixel, float cell)
    {
        // Up to the tile's edge beside a plot, so that wet neighbours meet without a seam, and short of the two rim cells of
        // an open side, so that the field keeps a light ragged edge; a plot running dry keeps only its middle.
        float rim = 2f * cell;
        float damp = DampInset * tile / 32f;
        float north = plot.RunsDry ? damp : (neighbours & PlotSides.North) != 0 ? 0f : rim;
        float east = plot.RunsDry ? damp : (neighbours & PlotSides.East) != 0 ? 0f : rim;
        float south = plot.RunsDry ? damp : (neighbours & PlotSides.South) != 0 ? 0f : rim;
        float west = plot.RunsDry ? damp : (neighbours & PlotSides.West) != 0 ? 0f : rim;
        batch.FillRectangle(new RectangleF(origin.X + west, origin.Y + north, tile - west - east, tile - north - south), Wet);

        // The sheen stays clear of the rim on every side.
        float inset = plot.RunsDry ? damp : rim;
        Vector2 middle = origin + new Vector2(inset);
        float span = tile - (2f * inset);
        for (int i = 0; i < 3; i++)
        {
            uint roll = TerrainSurface.Hash(plot.TileX, plot.TileY, SheenSalt + (uint)i);
            Vector2 at = Spot(roll, (i + (int)(roll >> 24)) & 3, middle, span, pixel);
            WildPixels.Block(batch, at, 0, 0, i == 0 ? 2 : 1, 1, s_sheen, cell);
        }
    }

    // A point on the grid inside one quarter of a square, clear of its edges.
    private static Vector2 Spot(uint roll, int quarter, Vector2 origin, float size, float pixel)
    {
        float half = size * 0.5f;
        Vector2 corner = origin + new Vector2((quarter & 1) * half, (quarter >> 1) * half);
        float x = ((roll & 0xFF) / 255f * 0.6f) + 0.2f;
        float y = (((roll >> 8) & 0xFF) / 255f * 0.6f) + 0.2f;
        return WildPixels.Snap(corner + new Vector2(x * half, y * half), pixel);
    }
}
