// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Rendering.Atmospherics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.App.Rendering.World.Terrain.Underground;

/// <summary>
/// Molten rock: a bright bed under drifts of dark crust that run across tiles, with a dark lip where it meets the ground.
/// The same wherever a tile is baked from.
/// </summary>
internal static class LavaPainter
{
    private const float Cell = 4f;
    private const int Cells = 8;
    private const float Drift = 22f;
    private const float Lip = 3f;
    private const uint CrustSalt = 53u;

    private static readonly ColorRgba s_bed = new(0xD8, 0x50, 0x12, 255);
    private static readonly ColorRgba s_bright = new(0xFF, 0xA8, 0x32, 255);
    private static readonly ColorRgba s_skin = new(0x8C, 0x2A, 0x0E, 255);
    private static readonly ColorRgba s_crust = new(0x45, 0x16, 0x10, 255);

    /// <summary>Paints the lava tile of <paramref name="canvas"/>; <paramref name="around"/> says where it meets other ground.</summary>
    public static void Paint(in TileCanvas canvas, in RockNeighbourhood around)
    {
        canvas.Local(0f, 0f, TileCanvas.Side, TileCanvas.Side, s_bed);
        for (int row = 0; row < Cells; row++)
        {
            // Cells of one tone lie as one run.
            int from = 0;
            ColorRgba? tone = Tone(canvas.Left, canvas.Top + (row * Cell));
            for (int column = 1; column <= Cells; column++)
            {
                ColorRgba? next = column < Cells ? Tone(canvas.Left + (column * Cell), canvas.Top + (row * Cell)) : null;
                if (column < Cells && next == tone)
                {
                    continue;
                }

                if (tone is { } color)
                {
                    canvas.Local(from * Cell, row * Cell, (column - from) * Cell, Cell, color);
                }

                from = column;
                tone = next;
            }
        }

        if (!around.Lava(0, -1))
        {
            canvas.Local(0f, 0f, TileCanvas.Side, Lip, s_crust);
        }

        if (!around.Lava(0, 1))
        {
            canvas.Local(0f, TileCanvas.Side - Lip, TileCanvas.Side, Lip, s_crust);
        }

        if (!around.Lava(-1, 0))
        {
            canvas.Local(0f, 0f, Lip, TileCanvas.Side, s_crust);
        }

        if (!around.Lava(1, 0))
        {
            canvas.Local(TileCanvas.Side - Lip, 0f, Lip, TileCanvas.Side, s_crust);
        }
    }

    // The tone of a cell by a smooth field over the world: crust in the hollows, its skin round it, a glare on the heights.
    private static ColorRgba? Tone(float x, float y)
    {
        float field = Field(x / Drift, y / Drift);
        return field < 0.36f ? s_crust
            : field < 0.45f ? s_skin
            : field > 0.7f ? s_bright
            : null;
    }

    private static float Field(float x, float y)
    {
        int x0 = (int)MathF.Floor(x);
        int y0 = (int)MathF.Floor(y);
        float u = x - x0;
        float v = y - y0;
        float top = float.Lerp(Knot(x0, y0), Knot(x0 + 1, y0), u);
        float bottom = float.Lerp(Knot(x0, y0 + 1), Knot(x0 + 1, y0 + 1), u);
        return float.Lerp(top, bottom, v);
    }

    private static float Knot(int x, int y) => AmbientAnimator.Hash01(CrustSalt, (y * 7919) + x);
}
