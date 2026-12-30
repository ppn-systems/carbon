// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Effects.Sheets;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Effects.Skills;

/// <summary>The shadow dash: afterimages of the figure.</summary>
internal static class ShadowDashPainter
{
    private const float Apart = 17f;

    /// <summary>The colour of the motes that gather before this skill.</summary>
    public static readonly ColorRgba Mote = new(167, 139, 250);

    /// <summary>Paints three fading copies of the figure's shape behind the dash, as bars.</summary>
    public static void Paint(ref PixelSurface surface, in CastFrame frame)
    {
        // The figure as bars from the feet up: how far right of the middle, how high and how wide.
        ReadOnlySpan<Vector3> bars =
        [
            new(0f, -32f, 7f), new(0f, -29f, 11f), new(0f, -26f, 11f), new(0f, -23f, 7f),
            new(0f, -19f, 15f), new(0f, -16f, 15f), new(0f, -13f, 11f), new(0f, -10f, 11f),
            new(-3.5f, -6f, 4.5f), new(3.5f, -6f, 4.5f), new(-4.5f, -3f, 4.5f), new(4.5f, -3f, 4.5f), new(-5f, 0f, 6f), new(5f, 0f, 6f),
        ];
        Span<byte> grid = stackalloc byte[PixelShapes.GridBytes];
        ReadOnlySpan<byte> alphas = [120, 70, 30];
        float spread = Math.Clamp(0.45f + (frame.Seconds / 0.16f), 0f, 1f);
        for (int copy = alphas.Length - 1; copy >= 0; copy--)
        {
            Vector2 foot = frame.Origin + new Vector2(0f, 7f) - (frame.Aim * (Apart * (copy + 1) * spread));
            PixelShapes shapes = new(grid, surface.Cell, foot + new Vector2(0f, -17f), new Vector2(18f, 22f));
            for (int i = 0; i < bars.Length; i++)
            {
                // Every other bar trails a little, so the copy reads as moving.
                Vector2 trail = frame.Aim * ((i & 1) == 0 ? 0f : -shapes.Block * 1.5f);
                shapes.Box(foot + new Vector2(bars[i].X, bars[i].Y - 1.5f) + trail, bars[i].Z, shapes.Block * 2f, 1);
            }

            // Lighter for nearer copies.
            ColorRgba tone = copy == 0 ? new ColorRgba(196, 181, 253) : copy == 1 ? Mote : new ColorRgba(139, 92, 246);
            Span<ColorRgba> inks = [tone.WithAlpha(alphas[copy])];
            shapes.Flush(ref surface, inks, frame.Opacity);
        }
    }
}
