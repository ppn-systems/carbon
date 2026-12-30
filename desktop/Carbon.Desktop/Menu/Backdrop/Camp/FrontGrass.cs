// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Menu.Backdrop.Camp;

/// <summary>Grass and reeds in the very front, darker than all else, swaying by up to two cells.</summary>
internal sealed class FrontGrass : IScenePart
{
    private static readonly ColorRgba s_blade = new(5, 9, 16, 255);
    private static readonly ColorRgba s_reedHead = new(20, 16, 24, 255);

    // Clumps as a share of the width, with their height and half width in cells: tall at the corners, low by the footer.
    private static readonly (float X, int Tall, int Half)[] s_clumps =
    [
        (0.000f, 46, 18), (0.040f, 14, 14), (0.105f, 13, 12), (0.215f, 14, 18), (0.268f, 27, 11), (0.335f, 12, 16),
        (0.455f, 7, 12), (0.610f, 10, 16), (0.705f, 24, 14), (0.760f, 12, 16), (0.865f, 10, 12), (0.955f, 30, 18),
        (1.000f, 48, 18),
    ];

    public void Draw(ICellCanvas canvas, SceneLayout layout, in SceneMoment moment)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(layout);
        int bottom = layout.Rows;
        canvas.Fill(layout.Left, bottom - 3, layout.Right - layout.Left, 3, s_blade);
        for (int c = 0; c < s_clumps.Length; c++)
        {
            (float share, int tall, int half) = s_clumps[c];
            int centre = layout.X(share);
            int blades = half * 2;
            for (int i = 0; i < blades; i++)
            {
                int seed = (c * 40) + i;
                int offset = CellHash.Range(seed, 131, -half, half);
                int height = Math.Max(3, (int)(tall * (1f - (MathF.Abs(offset) / (half * 1.5f))) * (0.55f + (0.45f * CellHash.Value(seed, 132)))));
                int bend = Math.Sign(offset) * (height / 7);
                float wave = MathF.Sin((moment.Time * 0.9f) - (centre * 0.03f) + (CellHash.Value(seed, 133) * 1.5f));
                int sway = (int)MathF.Round(wave * (height > 12 ? 2f : 1f));
                DrawBlade(canvas, centre + offset, bottom, height, bend + sway);
                if (tall >= 30 && i % 4 == 0)
                {
                    canvas.Fill(centre + offset + bend + sway - 1, bottom - height - 6, 2, 6, s_reedHead);
                    canvas.Fill(centre + offset + bend + sway - 1, bottom - height - 8, 1, 2, s_blade);
                }
            }
        }
    }

    // Three rising pieces, each shifted a little farther, make a bent blade.
    private static void DrawBlade(ICellCanvas canvas, int x, int bottom, int height, int lean)
    {
        int third = height / 3;
        canvas.Fill(x, bottom - third, 2, third, s_blade);
        canvas.Fill(x + (lean / 3), bottom - (2 * third), 2, third, s_blade);
        canvas.Fill(x + lean, bottom - height, 1, height - (2 * third), s_blade);
    }
}
