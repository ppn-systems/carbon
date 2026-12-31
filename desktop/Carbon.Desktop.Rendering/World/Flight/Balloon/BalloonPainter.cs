// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Flight.Balloon;

/// <summary>
/// Paints the one balloon in cells, docked or flying: only the size of a cell differs. Whatever stands in the basket is
/// drawn between <see cref="PaintBack"/> and <see cref="PaintFront"/>, the burner's flame after the back.
/// </summary>
internal static class BalloonPainter
{
    private static readonly ColorRgba s_outline = BalloonColors.Of(BalloonMaterial.Outline, 0, glow: 0, night: false);
    private static readonly ColorRgba s_pennant = new(0xF0, 0xC0, 0x40);
    private static readonly ColorRgba s_pennantShade = new(0xC0, 0x6A, 0x3C);

    /// <summary>Paints envelope, skirt, ropes, burner and pennant, the foot of the basket at (x, y).</summary>
    public static void PaintBack(ICellCanvas canvas, int x, int y, in BalloonPose pose)
    {
        Paint(canvas, BalloonShape.Back, x, y, in pose);
        PaintPennant(canvas, x + pose.Lean, y + BalloonShape.CrownRow - 8, pose.Flutter, pose.Downwind);
    }

    /// <summary>Paints the basket and what hangs on it.</summary>
    public static void PaintFront(ICellCanvas canvas, int x, int y, in BalloonPose pose)
    {
        Paint(canvas, BalloonShape.Front, x, y, in pose);
        Paint(canvas, BalloonShape.Hung, x + pose.Trail, y, in pose);
    }

    /// <summary>Returns how far the envelope stands downwind at a row: nothing at the skirt, the full lean at the crown.</summary>
    public static int ShiftAt(int row, int lean)
    {
        float share = Math.Clamp((BalloonShape.SkirtRow - row) / (float)(BalloonShape.SkirtRow - BalloonShape.CrownRow), 0f, 1f);
        return (int)MathF.Round(lean * share);
    }

    private static void Paint(ICellCanvas canvas, BalloonRun[] runs, int x, int y, in BalloonPose pose)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        foreach (BalloonRun run in runs)
        {
            int glow = Glow(run, pose.Burning);
            int sag = run.Material == BalloonMaterial.Rope ? SagAt(run.Y, pose.Trail) : 0;
            canvas.Fill(
                x + run.X + ShiftAt(run.Y, pose.Lean) + sag,
                y + run.Y,
                run.Length,
                1,
                BalloonColors.Of(run.Material, run.Value, glow, pose.Night));
        }
    }

    // The burner lights from below, in steps: the foot of the envelope most, the lower third and the ropes a step.
    private static int Glow(in BalloonRun run, bool burning)
    {
        if (!burning || run.Y < BalloonShape.LitRow || run.Y >= BalloonShape.RimRow)
        {
            return 0;
        }

        bool envelope = run.Y < BalloonShape.SkirtRow;
        return envelope && run.Y >= BalloonShape.GlowRow ? 2 : envelope || run.Material == BalloonMaterial.Rope ? 1 : 0;
    }

    // The ropes hang a cell behind the swing at their middle and not at their ends.
    private static int SagAt(int row, int trail)
    {
        float share = (row - (BalloonShape.SkirtRow + 2)) / (float)(BalloonShape.RimRow - 1 - (BalloonShape.SkirtRow + 2));
        return share is > 0.2f and < 0.8f ? Math.Sign(trail) : 0;
    }

    // A long triangle that flies downwind from the top of the mast, in three pictures.
    private static void PaintPennant(ICellCanvas canvas, int x, int y, int flutter, int downwind)
    {
        for (int column = 1; column <= 9; column++)
        {
            int wave = column < 3 ? 0 : ((column + (flutter * 2)) / 3 % 3) - 1;
            int height = column <= 3 ? 4 : column <= 6 ? 3 : column <= 8 ? 2 : 1;
            int top = y + wave + ((4 - height) / 2);
            canvas.Fill(x + (downwind * column), top - 1, 1, 1, s_outline);
            canvas.Fill(x + (downwind * column), top, 1, height, s_pennant);
            canvas.Fill(x + (downwind * column), top + height - 1, 1, 1, s_pennantShade);
            canvas.Fill(x + (downwind * column), top + height, 1, 1, s_outline);
        }
    }
}
