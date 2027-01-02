// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Rendering.Cells;
using Carbon.Graphics.Batching.Common;

namespace Carbon.App.Rendering.World.Terrain.Underground;

/// <summary>
/// Molten rock: plates of dark crust drifting on a bright bed, the seams between them glowing, and a cooled ragged bank
/// with a white-hot lip wherever it meets the ground. A pure function of the world, so it is the same wherever a tile is
/// baked from. Cells of one colour in a row are laid as one rectangle.
/// </summary>
internal static class LavaPainter
{
    /// <summary>The side of a cell in picture units.</summary>
    public const float Cell = 4f;

    private const int Cells = (int)(TileCanvas.Side / Cell);
    private const int PlateSpan = 7;
    private const uint SiteSalt = 53u;
    private const uint PlateSalt = 61u;
    private const uint BankSalt = 67u;
    private const uint HeatSalt = 71u;

    private static readonly ColorRgba s_crust = new(0x1E, 0x0A, 0x09, 255);
    private static readonly ColorRgba s_crustLit = new(0x3A, 0x12, 0x0C, 255);
    private static readonly ColorRgba s_deep = new(0x6E, 0x16, 0x06, 255);
    private static readonly ColorRgba s_bed = new(0xA8, 0x28, 0x06, 255);
    private static readonly ColorRgba s_hot = new(0xE8, 0x62, 0x0E, 255);
    private static readonly ColorRgba s_white = new(0xFF, 0xB8, 0x3C, 255);
    private static readonly ColorRgba s_bank = new(0x14, 0x08, 0x08, 255);
    private static readonly ColorRgba s_lip = new(0xFF, 0x86, 0x1C, 255);

    /// <summary>Paints the lava tile of <paramref name="canvas"/>.</summary>
    public static void Paint(in TileCanvas canvas, in RockNeighbourhood around)
    {
        Span<ColorRgba> row = stackalloc ColorRgba[Cells];
        for (int y = 0; y < Cells; y++)
        {
            for (int x = 0; x < Cells; x++)
            {
                row[x] = ColorAt((canvas.TileX * Cells) + x, (canvas.TileY * Cells) + y, x, y, in around);
            }

            int from = 0;
            for (int x = 1; x <= Cells; x++)
            {
                if (x == Cells || row[x] != row[from])
                {
                    canvas.Local(from * Cell, y * Cell, (x - from) * Cell, Cell, row[from]);
                    from = x;
                }
            }
        }
    }

    private static ColorRgba ColorAt(int cellX, int cellY, int x, int y, in RockNeighbourhood around)
    {
        int bank = BankDistance(x, y, in around);
        if (bank < 3)
        {
            // How far the crust reaches in differs from cell to cell, in steps of two cells.
            int reach = 1 + (int)(CellHash.Of(cellX >> 1, cellY >> 1, BankSalt) % 2u);
            if (bank < reach)
            {
                return s_bank;
            }

            if (bank == reach)
            {
                return s_lip;
            }
        }

        // The two nearest plate sites: close to equal means a seam.
        int px = FloorDiv(cellX, PlateSpan);
        int py = FloorDiv(cellY, PlateSpan);
        float first = float.MaxValue;
        float second = float.MaxValue;
        uint plate = 0u;
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                uint draw = CellHash.Of(px + dx, py + dy, SiteSalt);
                float sx = ((px + dx) * PlateSpan) + (draw % PlateSpan);
                float sy = ((py + dy) * PlateSpan) + ((draw >> 8) % PlateSpan);
                float away = ((cellX - sx) * (cellX - sx)) + ((cellY - sy) * (cellY - sy));
                if (away < first)
                {
                    second = first;
                    first = away;
                    plate = CellHash.Of(px + dx, py + dy, PlateSalt);
                }
                else if (away < second)
                {
                    second = away;
                }
            }
        }

        float seam = MathF.Sqrt(second) - MathF.Sqrt(first);
        bool hot = Heat(cellX, cellY) > 0.62f;
        if (seam < 0.8f)
        {
            return hot ? s_white : s_hot;
        }

        if (seam < 1.7f)
        {
            return hot ? s_hot : s_bed;
        }

        // Two plates in three have a skin; the others lie open.
        if (plate % 3u == 0u)
        {
            return hot ? s_bed : s_deep;
        }

        return seam < 2.5f ? s_crustLit : s_crust;
    }

    // How many cells this one lies from ground that is no lava, up to three.
    private static int BankDistance(int x, int y, in RockNeighbourhood around)
    {
        int least = 3;
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if ((dx == 0 && dy == 0) || around.Lava(dx, dy))
                {
                    continue;
                }

                int across = dx < 0 ? x : dx > 0 ? Cells - 1 - x : 0;
                int down = dy < 0 ? y : dy > 0 ? Cells - 1 - y : 0;

                // A corner is taken round, so that a bank turns without a step.
                int away = across > 0 && down > 0 ? across + down - 1 : Math.Max(across, down);
                least = Math.Min(least, away);
            }
        }

        return least;
    }

    // Broad patches, some of them hotter.
    private static float Heat(int cellX, int cellY)
    {
        const float Field = 22f;
        float fx = cellX / Field;
        float fy = cellY / Field;
        int x0 = (int)MathF.Floor(fx);
        int y0 = (int)MathF.Floor(fy);
        float tx = fx - x0;
        float ty = fy - y0;
        float top = float.Lerp(CellHash.Unit(x0, y0, HeatSalt), CellHash.Unit(x0 + 1, y0, HeatSalt), tx);
        float bottom = float.Lerp(CellHash.Unit(x0, y0 + 1, HeatSalt), CellHash.Unit(x0 + 1, y0 + 1, HeatSalt), tx);
        return float.Lerp(top, bottom, ty);
    }

    private static int FloorDiv(int value, int divisor) => (value / divisor) - (value % divisor < 0 ? 1 : 0);
}
