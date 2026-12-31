// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Common;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Landmarks.Outposts;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Structures.Bakers;

/// <summary>
/// Paints the ground of an outpost (ADR-205) from its site, under whatever stands there: one patch with a ragged edge,
/// shaded by noise over the world, so it has no holes, no tile edges and no two alike. Trodden earth for a camp, a
/// broken paving for a tower, scorched ash round an altar.
/// </summary>
internal static class OutpostGroundBaker
{
    // Cells of 4 units, a quarter of a world pixel's block of the art.
    private const int Cells = 8;
    private const float CellUnits = 32f / Cells;

    private const float Radius = 6.6f;
    private const float Ragged = 2.6f;
    private const float Fringe = 1.1f;

    private static readonly ColorRgba[] s_earth = [new(112, 84, 52, 235), new(128, 98, 62, 235), new(142, 112, 72, 235)];
    private static readonly ColorRgba[] s_paving = [new(108, 110, 120, 240), new(126, 128, 138, 240), new(142, 143, 150, 240)];
    private static readonly ColorRgba[] s_grit = [new(116, 100, 78, 190), new(132, 114, 88, 190), new(120, 108, 92, 190)];
    private static readonly ColorRgba[] s_ash = [new(48, 42, 50, 225), new(62, 55, 64, 225), new(76, 68, 76, 225)];
    private static readonly ColorRgba s_seam = new(88, 86, 92, 230);
    private static readonly ColorRgba s_pebble = new(178, 160, 128, 255);
    private static readonly ColorRgba s_straw = new(203, 172, 92, 230);
    private static readonly ColorRgba s_ember = new(214, 96, 40, 255);
    private static readonly ColorRgba s_rune = new(112, 78, 150, 170);

    /// <summary>Paints what the tile has of an outpost's ground.</summary>
    public static void Bake(ChunkMeshBuilder builder, int wtx, int wty, float x, float y, ChunkWorld2D world, float tileSize)
    {
        if (world.Generator is not IOutpostSites { Outposts: { } outposts })
        {
            return;
        }

        (int cellX, int cellY) = OutpostResolver.Grid.CellOfTile(wtx, wty);
        if (!OutpostResolver.Grid.CouldStandNear(cellX, cellY, GridRect.At(wtx, wty), OutpostLayouts.MaxReach))
        {
            return;
        }

        OutpostSite site = outposts.GetCell(cellX, cellY);
        if (!OutpostResolver.InSite(in site, wtx, wty))
        {
            return;
        }

        StructureSurface t = new(builder, null, 255);
        bool fallen = world.HasFallen(site.TileX, site.TileY);
        float u = tileSize / 32f;
        for (int j = 0; j < Cells; j++)
        {
            for (int i = 0; i < Cells; i++)
            {
                // In tiles from the banner's centre.
                float dx = wtx - site.TileX + ((i + 0.5f) / Cells) - 0.5f;
                float dy = wty - site.TileY + ((j + 0.5f) / Cells) - 0.5f;
                int gx = (wtx * Cells) + i;
                int gy = (wty * Cells) + j;
                float inside = Radius + ((Noise(gx, gy, 14) - 0.5f) * Ragged) - MathF.Sqrt((dx * dx) + (dy * dy));
                uint grain = TileVariation.TileHash(gx, gy);

                // The fringe thins out in speckles instead of ending on a line.
                if (inside <= 0f || (inside < Fringe && grain % 100u > inside / Fringe * 100f))
                {
                    continue;
                }

                ColorRgba colour = Colour(site.Kind, gx, gy, grain, dx, dy);
                if (fallen && colour == s_ember)
                {
                    colour = s_pebble; // the coals are out
                }

                t.Rect(x + (i * CellUnits * u), y + (j * CellUnits * u), CellUnits * u, CellUnits * u, colour);
            }
        }
    }

    private static ColorRgba Colour(OutpostKind kind, int gx, int gy, uint grain, float dx, float dy)
    {
        float patch = (Noise(gx, gy, 22) * 0.7f) + (Noise(gx + 977, gy - 313, 7) * 0.3f);
        int shade = patch < 0.42f ? 0 : patch < 0.6f ? 1 : 2;
        switch (kind)
        {
            case OutpostKind.BrokenWatchtower:
                if (Noise(gx - 421, gy + 733, 18) < 0.5f)
                {
                    return grain % 41u == 0u ? s_pebble : s_grit[shade];
                }

                // Flags of their own length in each row, one here and there a shade off.
                int row = (int)MathF.Floor(gy / 5f);
                int length = 5 + (int)(TileVariation.TileHash(row, 71) % 4u);
                int along = gx + (int)(TileVariation.TileHash(row, 13) % 16u);
                int flag = (int)MathF.Floor((float)along / length);
                bool isSeam = gy - (row * 5) == 0 || along - (flag * length) == 0;
                return isSeam ? s_seam : s_paving[(shade + (int)(TileVariation.TileHash(flag, row) % 3u)) % 3];
            case OutpostKind.AshenAltar:
                float ring = MathF.Sqrt((dx * dx) + (dy * dy));
                if (MathF.Abs(ring - 4.2f) < 0.08f && Noise(gx + 51, gy + 87, 9) > 0.42f)
                {
                    return s_rune;
                }

                return grain % 97u == 0u ? s_ember : s_ash[shade];
            case OutpostKind.GnollCamp:
            default:
                return grain % 67u == 0u ? s_pebble : grain % 89u == 1u ? s_straw : s_earth[shade];
        }
    }

    // Value noise over the world's cells, so neighbor tiles and chunks always agree.
    private static float Noise(int gx, int gy, int period)
    {
        int x0 = (int)MathF.Floor((float)gx / period);
        int y0 = (int)MathF.Floor((float)gy / period);
        float fx = ((float)gx / period) - x0;
        float fy = ((float)gy / period) - y0;
        fx = fx * fx * (3f - (2f * fx));
        fy = fy * fy * (3f - (2f * fy));
        float top = float.Lerp(Corner(x0, y0), Corner(x0 + 1, y0), fx);
        float bottom = float.Lerp(Corner(x0, y0 + 1), Corner(x0 + 1, y0 + 1), fx);
        return float.Lerp(top, bottom, fy);
    }

    private static float Corner(int x, int y) => (TileVariation.TileHash(x, y) & 0xFFFFu) / 65535f;
}
