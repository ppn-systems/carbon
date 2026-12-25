// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.World.Farming;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.World.Terrain;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Farming;

/// <summary>
/// What the soil of a plot shows beyond its baked furrows (resources/art/structures/farm_plot.cvg.json) and depends on
/// its neighbours or its water: a ragged rim where the field ends, clods, and wet earth. Allocation-free.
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

    // A rim is two art pixels deep and broken into this many stretches a side.
    private const int RimStretches = 3;

    // The part of the tile that stays wet longest, in 32nds of it.
    private const float DampInset = 6f;

    /// <summary>Draws the rim, the clods and the wet of one plot whose tile starts at <paramref name="origin"/>.</summary>
    public static void Draw(GeometryBatch batch, in FarmPlotView plot, PlotSides neighbours, Vector2 origin, float tile)
    {
        float pixel = WildPixels.Of(batch);
        DrawRim(batch, plot.TileX, plot.TileY, neighbours, origin, tile, pixel);
        DrawClods(batch, plot.TileX, plot.TileY, origin, tile, pixel);
        if (plot.Watered)
        {
            DrawWet(batch, in plot, origin, tile, pixel);
        }
    }

    private static void DrawRim(GeometryBatch batch, int x, int y, PlotSides neighbours, Vector2 origin, float tile, float pixel)
    {
        for (int side = 0; side < 4; side++)
        {
            if ((neighbours & (PlotSides)(1 << side)) != 0)
            {
                continue;
            }

            // North and west catch the light from the upper left, south and east lie in shade.
            bool lit = side is 0 or 3;
            uint hash = TerrainSurface.Hash(x, y, RimSalt + (uint)side);
            float from = 0f;
            for (int stretch = 0; stretch < RimStretches; stretch++)
            {
                uint part = hash >> (stretch * 8);
                float to = stretch == RimStretches - 1 ? tile : ((stretch + 1) * tile / RimStretches) + ((((int)(part & 3)) - 1) * pixel);

                // The middle stretch is the other depth than its neighbours, so the edge never runs straight.
                float depth = (((hash & 1) != 0) ^ (stretch == 1) ? 2 : 1) * pixel;
                ColorRgba colour = lit ^ (stretch == 1) ? s_ridge : s_furrow;
                batch.FillRectangle(Stretch(side, origin, tile, from, to - from, depth), colour);
                from = to;
            }
        }
    }

    // A piece of one side (north, east, south, west) lying inside the tile.
    private static RectangleF Stretch(int side, Vector2 origin, float tile, float from, float length, float depth) => side switch
    {
        0 => new RectangleF(origin.X + from, origin.Y, length, depth),
        1 => new RectangleF(origin.X + tile - depth, origin.Y + from, depth, length),
        2 => new RectangleF(origin.X + from, origin.Y + tile - depth, length, depth),
        _ => new RectangleF(origin.X, origin.Y + from, depth, length),
    };

    // Two to four lumps of earth, each in a quarter of its own so they never heap up.
    private static void DrawClods(GeometryBatch batch, int x, int y, Vector2 origin, float tile, float pixel)
    {
        uint hash = TerrainSurface.Hash(x, y, ClodSalt);
        int clods = 2 + (int)(hash % 3);
        for (int i = 0; i < clods; i++)
        {
            uint roll = TerrainSurface.Hash(x, y, ClodSalt + 1u + (uint)i);
            Vector2 at = Spot(roll, (i + (int)(hash >> 8)) & 3, origin, tile, pixel);
            WildPixels.Block(batch, at, 0, 0, 2, 1, (roll & 0x10000) != 0 ? s_ridge : s_furrow, pixel);
        }
    }

    private static void DrawWet(GeometryBatch batch, in FarmPlotView plot, Vector2 origin, float tile, float pixel)
    {
        // Exactly the tile, so that wet neighbours meet without a seam; a plot running dry keeps only its middle.
        float inset = plot.RunsDry ? DampInset * tile / 32f : 0f;
        batch.FillRectangle(new RectangleF(origin.X + inset, origin.Y + inset, tile - (2f * inset), tile - (2f * inset)), Wet);

        Vector2 middle = origin + new Vector2(inset);
        float span = tile - (2f * inset);
        for (int i = 0; i < 3; i++)
        {
            uint roll = TerrainSurface.Hash(plot.TileX, plot.TileY, SheenSalt + (uint)i);
            Vector2 at = Spot(roll, (i + (int)(roll >> 24)) & 3, middle, span, pixel);
            WildPixels.Block(batch, at, 0, 0, i == 0 ? 2 : 1, 1, s_sheen, pixel);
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
