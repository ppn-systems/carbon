// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Menu.Backdrop.Scenery;

/// <summary>The moon's path on the water, short dashes that shorten and shift, and a few slow ripples.</summary>
internal sealed class WaterMotion : IScenePart
{
    private static readonly ColorRgba s_bright = new(206, 212, 224, 235);
    private static readonly ColorRgba s_soft = new(126, 144, 188, 210);
    private static readonly ColorRgba s_ripple = new(40, 52, 90, 220);
    private static readonly (float X, int Down, float Speed)[] s_ripples = [(0.36f, 11, 0.13f), (0.58f, 22, 0.09f), (0.69f, 7, 0.11f)];

    public void Draw(ICellCanvas canvas, SceneLayout layout, in SceneMoment moment)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(layout);
        int horizon = layout.Horizon;
        int bottom = layout.GroundEdge(layout.MoonX);
        for (int y = horizon + 2; y < bottom; y += 2)
        {
            float down = (y - horizon) / (float)Math.Max(1, bottom - horizon);
            int reach = 4 + (int)(down * 13f);
            for (int i = 0; i < 3; i++)
            {
                float phase = (moment.Time * (0.7f + CellHash.Value(y, i))) + (CellHash.Value(i, y) * MathF.Tau);
                float swell = MathF.Sin(phase);
                int length = (int)MathF.Round((1.5f + (down * 4f)) * (0.55f + (0.75f * swell)) * (i == 0 ? 1.6f : 1f));
                if (length < 1)
                {
                    continue;
                }

                int spread = i == 0 ? reach / 3 : reach;
                int x = layout.MoonX + CellHash.Range(y, i + 3, -spread, spread) + (int)MathF.Round(MathF.Cos(phase) * 1.5f);
                canvas.Span(x - (length / 2), x - (length / 2) + length, y, i == 0 ? s_bright : s_soft);
            }
        }

        foreach ((float share, int down, float speed) in s_ripples)
        {
            float t = moment.Time * speed % 1f;
            int half = 4 + (int)(t * 18f);
            ColorRgba color = s_ripple.WithAlphaFactor(MathF.Sin(t * MathF.PI));
            int x = layout.X(share);
            int y = horizon + down;
            canvas.Span(x - half, x - (half / 2), y, color);
            canvas.Span(x + (half / 2), x + half, y, color);
            canvas.Span(x - (half / 3), x + (half / 3), y + 2, color);
        }
    }
}
