// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Sky.Clouds;

/// <summary>Now and then a star falls across the night, as it does behind the menu.</summary>
internal static class ShootingStarPainter
{
    public const float Period = 31f;
    private const float Flight = 0.9f;
    private const int Travel = 90;
    private const int Tail = 16;

    private static readonly ColorRgba s_head = new(0xFF, 0xFF, 0xFF);
    private static readonly ColorRgba s_tail = new(0xBC, 0xD0, 0xFF);

    /// <summary>Returns how far through its fall the star of this stretch of time is, or -1 when none falls.</summary>
    public static float Progress(float time)
    {
        int turn = (int)(time / Period);
        float since = time - (turn * Period) - 4f - (CellHash.Value(turn, 411) * 12f);
        return since < 0f || since > Flight ? -1f : since / Flight;
    }

    public static void Paint(ICellCanvas canvas, in SkyView view)
    {
        float t = Progress(view.Time);
        float showing = StarPainter.ShowingAt(view.Night, view.Rain);
        if (t < 0f || showing <= 0f || view.ReduceMotion || view.Low)
        {
            return;
        }

        int turn = (int)(view.Time / Period);
        int side = CellHash.Value(turn, 412) > 0.5f ? 1 : -1;
        float fade = MathF.Min(1f, MathF.Min(t * 4f, (1f - t) * 3f)) * showing;
        int startX = view.CellOf(view.Bounds.X + (view.Bounds.Width * (0.2f + (0.6f * CellHash.Value(turn, 413)))));
        int startY = view.CellOf(view.Bounds.Y + (view.Bounds.Height * 0.12f));
        int travelled = (int)(t * Travel);
        for (int k = 0; k < Tail; k++)
        {
            int along = travelled - k;
            ColorRgba color = (k == 0 ? s_head : s_tail).WithAlphaFactor(fade * (1f - (k / (float)Tail)));
            canvas.Fill(startX + (side * along), startY + (along / 2), k < 2 ? 2 : 1, 1, color);
        }
    }
}
