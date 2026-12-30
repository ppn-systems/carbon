// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Menu.Backdrop.Scenery;

/// <summary>The near shore the camp stands on: a lit lip at the water, dark earth, a few stones and tufts in clusters.</summary>
internal sealed class ShorePainter : IScenePainting
{
    private static readonly ColorRgba s_lip = new(48, 66, 82, 255);
    private static readonly ColorRgba s_grass = new(30, 46, 54, 255);
    private static readonly ColorRgba s_soil = new(21, 31, 43, 255);
    private static readonly ColorRgba s_deep = new(16, 23, 35, 255);
    private static readonly ColorRgba s_path = new(38, 38, 48, 255);
    private static readonly ColorRgba s_stone = new(46, 56, 74, 255);
    private static readonly ColorRgba s_stoneLit = new(72, 84, 108, 255);
    private static readonly ColorRgba s_tuft = new(36, 56, 56, 255);

    public void Paint(ICellCanvas canvas, SceneLayout layout)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(layout);
        for (int x = layout.Left; x < layout.Right; x++)
        {
            int top = layout.GroundEdge(x);
            int bottom = layout.Rows;
            canvas.Fill(x, top, 1, bottom - top, s_soil);
            canvas.Fill(x, top, 1, 1, s_lip);
            canvas.Fill(x, top + 1, 1, 3 + (int)(CellHash.Value(x / 3, 81) * 3f), s_grass);
            int deep = layout.Y(0.945f) + (int)(MathF.Sin(x * 0.07f) * 3f) + ((x % 3) == 0 ? 1 : 0);
            canvas.Fill(x, deep, 1, bottom - deep, s_deep);
        }

        // Trodden earth in front of the tent and the cottage door.
        canvas.Ellipse(layout.FireX + 4, layout.Ground + 3, 44, 7, s_path);
        canvas.Ellipse(layout.CottageLeft + 30, layout.Ground + 4, 26, 5, s_path);
        canvas.Ellipse(layout.CottageLeft + 16, layout.Ground + 9, 18, 3, s_path);

        for (int i = 0; i < 16; i++)
        {
            bool left = i < 8;
            int clusterX = left ? layout.X(0.02f + (CellHash.Value(i, 83) * 0.30f)) : layout.X(0.66f + (CellHash.Value(i, 83) * 0.33f));
            int clusterY = Math.Max(layout.GroundEdge(clusterX) + 4, layout.Y(0.86f) + CellHash.Range(i, 84, -8, 22));
            for (int k = 0; k < 4; k++)
            {
                int x = clusterX + CellHash.Range(i, 85 + k, -7, 7);
                int y = clusterY + CellHash.Range(i, 95 + k, -2, 2);
                canvas.Fill(x, y - 2, 1, 2, s_tuft);
                canvas.Fill(x + 2, y - 1, 1, 1, s_tuft);
                canvas.Fill(x - 1, y, 4, 1, s_grass);
            }

            if (i % 3 == 0)
            {
                canvas.Fill(clusterX + 9, clusterY, 5, 2, s_stone);
                canvas.Fill(clusterX + 10, clusterY - 1, 3, 1, s_stoneLit);
            }
        }

        // Stones along the water.
        for (int i = 0; i < 9; i++)
        {
            int x = layout.X(0.28f + (i * 0.055f) + (CellHash.Value(i, 87) * 0.02f));
            int y = layout.GroundEdge(x);
            int w = CellHash.Range(i, 88, 2, 6);
            canvas.Fill(x, y - 1, w, 3, s_stone);
            canvas.Fill(x + 1, y - 2, w - 2, 1, s_stoneLit);
        }
    }
}
