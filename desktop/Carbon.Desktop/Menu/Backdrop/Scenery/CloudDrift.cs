// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Menu.Backdrop.Scenery;

/// <summary>Thin clouds of a few flat puffs that drift past above the title, lit on the side that faces the moon.</summary>
internal sealed class CloudDrift : IScenePart
{
    private static readonly ColorRgba s_body = new(54, 68, 108, 150);
    private static readonly ColorRgba s_under = new(34, 44, 78, 150);
    private static readonly ColorRgba s_lit = new(108, 128, 178, 170);

    private static readonly (float Start, int Row, int Puffs, float Speed)[] s_clouds =
    [
        (0.10f, 28, 4, 1.1f), (0.40f, 12, 3, 0.7f), (0.79f, 34, 5, 0.9f), (0.93f, 20, 3, 1.3f),
    ];

    public void Draw(ICellCanvas canvas, SceneLayout layout, in SceneMoment moment)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(layout);
        int span = layout.Columns + 100;
        for (int c = 0; c < s_clouds.Length; c++)
        {
            (float start, int row, int puffs, float speed) = s_clouds[c];
            int left = (int)(((start * span) + (moment.Time * speed)) % span) - 60;
            int y = row * layout.Rows / 270;
            bool moonRight = left + 30 < layout.MoonX;
            int x = left;
            for (int p = 0; p < puffs; p++)
            {
                int half = CellHash.Range(c, p, 8, 17);
                int lift = CellHash.Range(c, p + 9, 0, 2) - (p == puffs / 2 ? 2 : 0);
                DrawPuff(canvas, x + half, y + lift, half, moonRight);
                x += half + CellHash.Range(c, p + 20, 3, 8);
            }
        }
    }

    // Four stepped rows: a rounded top, a long waist and a flat, darker underside.
    private static void DrawPuff(ICellCanvas canvas, int cx, int y, int half, bool moonRight)
    {
        int top = half / 2;
        int lean = moonRight ? 2 : -2;
        canvas.Span(cx - top + lean, cx + top + lean, y - 2, s_body);
        canvas.Span(cx - half + 3, cx + half - 3, y - 1, s_body);
        canvas.Span(cx - half, cx + half, y, s_body);
        canvas.Span(cx - half + 4, cx + half - 2, y + 1, s_under);
        if (moonRight)
        {
            canvas.Span(cx + lean, cx + top + lean, y - 2, s_lit);
            canvas.Span(cx + half - 9, cx + half - 3, y - 1, s_lit);
            canvas.Span(cx + half - 4, cx + half, y, s_lit);
        }
        else
        {
            canvas.Span(cx - top + lean, cx + lean, y - 2, s_lit);
            canvas.Span(cx - half + 3, cx - half + 9, y - 1, s_lit);
            canvas.Span(cx - half, cx - half + 4, y, s_lit);
        }
    }
}
