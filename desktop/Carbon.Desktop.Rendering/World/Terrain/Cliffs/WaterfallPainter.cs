// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Topography;
using static Carbon.Desktop.Rendering.World.Terrain.ChunkTerrainRenderer;

namespace Carbon.Desktop.Rendering.World.Terrain.Cliffs;

/// <summary>Waterfalls: the curtain over a drop, the curtains seen from the side and the splash below.</summary>
internal static class WaterfallPainter
{
    private static readonly ColorRgba s_foam = new(255, 255, 255, 235);
    private static readonly ColorRgba s_foamSoft = new(224, 242, 254, 170);
    private static readonly ColorRgba s_curtainTop = new(110, 205, 245, 235);
    private static readonly ColorRgba s_curtainBottom = new(40, 150, 210, 235);
    private static readonly ColorRgba s_streak = new(200, 236, 252, 220);

    /// <summary>The deep colour of a curtain, for the edge of its far side.</summary>
    public static ColorRgba Deep => s_curtainBottom;

    /// <summary>The curtain seen from the side of a water tile, on the east or the west.</summary>
    public static void Side(ChunkMeshBuilder builder, float x, float y, float s, bool east)
    {
        if (east)
        {
            builder.AddRectangle(new RectangleF(x + s - 7f, y, 7f, s), s_curtainTop);
            builder.AddRectangle(new RectangleF(x + s - 3f, y, 3f, s), s_curtainBottom);
            builder.AddRectangle(new RectangleF(x + s - 8f, y, 2f, s), s_foam);
            return;
        }

        builder.AddRectangle(new RectangleF(x, y, 7f, s), s_curtainTop);
        builder.AddRectangle(new RectangleF(x, y, 3f, s), s_curtainBottom);
        builder.AddRectangle(new RectangleF(x + 6f, y, 2f, s), s_foam);
    }

    // Waterfall: lighter top half, deeper bottom half, a foaming lip, and falling streaks.
    public static void Curtain(ChunkMeshBuilder builder, List<WaterfallEdge> waterfalls, Vector2 a, Vector2 b, int wtx, int wty)
    {
        const float H = TopographyRules.CliffFaceHeight;
        waterfalls.Add(new WaterfallEdge(a, b, (wtx * 73856093) ^ (wty * 19349663)));
        CliffSlab.Add(builder, a, b, 0f, 1f, 0f, H * 0.5f, s_curtainTop);
        CliffSlab.Add(builder, a, b, 0f, 1f, H * 0.5f, H * 0.5f, s_curtainBottom);
        Vector2 dir = b - a;
        uint h = (uint)((wtx * 73856093) ^ (wty * 19349663));
        for (int i = 0; i < 5; i++)
        {
            h = (h ^ (h >> 13)) * 0x5BD1E995;
            float t = ((i + 0.5f) / 5f) + (((((h >> 8) & 0xFF) / 255f) - 0.5f) * 0.12f);
            float w = 1.5f + ((h & 3) * 0.75f);
            Vector2 p = a + (dir * t);
            float len = H * (0.55f + (((h >> 16) & 0xFF) / 255f * 0.45f));
            builder.AddRectangle(new RectangleF(p.X - (w * 0.5f), p.Y + 2f, w, len), (i & 1) == 0 ? s_streak : s_foamSoft);
        }

        // Foam lip with small bubbles along the edge
        CliffSlab.Add(builder, a, b, 0f, 1f, -1f, 3f, s_foam);
        for (int i = 0; i < 4; i++)
        {
            Vector2 p = a + (dir * ((i + 0.5f) / 4f));
            builder.AddRectangle(new RectangleF(p.X - 2.5f, p.Y - 2.5f, 5f, 3f), s_foam);
        }
    }

    // Splash pool drawn on the lower tile right below a waterfall (the falling tile's own cell cannot draw
    // there: the next row of tiles is drawn after it and would cover the splash).
    public static void Splash(
        CliffBaker.ISurroundings around, ChunkMeshBuilder builder, int lx, int ly, int wtx, int wty, float x, float y, in MapTile tile, float tileSize)
    {
        if (tile.Biome != BiomeKind.ShallowWater)
        {
            return;
        }

        ref readonly MapTile north = ref around.TileAt(lx, ly - 1);
        if (north.Biome != BiomeKind.ShallowWater || north.HeightLevel <= tile.HeightLevel)
        {
            return;
        }

        // Scattered foam clumps rather than a full-width bar, so slanted falls do not leave a staircase.
        float s = tileSize;
        uint h = (uint)((wtx * 83492791) ^ (wty * 19349663));
        for (int i = 0; i < 4; i++)
        {
            h = (h ^ (h >> 13)) * 0x5BD1E995;
            float bx = x + 2f + ((h & 0xFF) / 255f * (s - 14f));
            float by = y + 1f + (((h >> 8) & 0xFF) / 255f * 8f);
            float w = 7f + ((h >> 16) & 7);
            builder.AddRectangle(new RectangleF(bx, by, w, 3f), s_foam);
            builder.AddRectangle(new RectangleF(bx + 1f, by + 3f, w - 2f, 2f), s_foamSoft);
        }
    }
}
