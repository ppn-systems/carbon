// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Menu.Backdrop.Scenery;

/// <summary>The far shore mirrored in the lake: the dark of the forest hanging down, broken by the water's lines.</summary>
internal sealed class LakeReflections : IScenePainting
{
    private static readonly ColorRgba s_forest = new(9, 16, 33, 255);
    private static readonly ColorRgba s_range = new(15, 23, 45, 255);
    private static readonly ColorRgba s_shoreline = new(38, 52, 86, 255);
    private static readonly ColorRgba s_glint = new(36, 49, 82, 255);

    public void Paint(ICellCanvas canvas, SceneLayout layout)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(layout);
        int horizon = layout.Horizon;
        int depth = layout.Rows - horizon;
        for (int x = layout.Left; x < layout.Right; x++)
        {
            int range = MountainRange.Near.HeightAt(layout, x, out _) * 2 / 3;
            float aside = Math.Clamp(layout.Aside(x) / 40f, 0f, 1f);
            int forest = 4 + (int)(layout.Rows * (0.025f + (0.075f * aside)) * (0.5f + (0.5f * CellHash.Value(x / 4, 71)))) + ((x % 5) == 2 ? 3 : 0);
            for (int d = 1; d < Math.Min(depth, Math.Max(range, forest) + 6); d++)
            {
                // Lower down the water breaks the image more often and pushes rows sideways.
                int wobble = d / 6 % 2 * 2;
                if (d > 6 && (d % 5 == 0 || (d > forest - 4 && CellHash.Value((x + wobble) / 5, d) > 0.5f)))
                {
                    continue;
                }

                if (d < forest)
                {
                    canvas.Dot(x + wobble, horizon + d, s_forest);
                }
                else if (d < range)
                {
                    canvas.Dot(x + wobble, horizon + d, s_range);
                }
            }
        }

        // The far waterline catches the light in broken stretches, brightest away from the middle.
        for (int x = layout.Left, i = 0; x < layout.Right; i++)
        {
            int length = CellHash.Range(i, 77, 5, 34);
            ColorRgba line = layout.Aside(x) > 12 && i % 3 != 0 ? s_shoreline : s_glint;
            canvas.Fill(x, horizon + (i % 5 == 0 ? 1 : 0), length, 1, line);
            x += length + CellHash.Range(i, 78, 1, 12);
        }

        for (int i = 0; i < 70; i++)
        {
            int y = horizon + 3 + (int)(CellHash.Value(i, 73) * (depth * 0.45f));
            int x = layout.Left + (int)(CellHash.Value(i, 74) * layout.Grid.LayerColumns);
            canvas.Span(x, x + CellHash.Range(i, 75, 3, 12), y, s_glint);
        }
    }
}
