// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Menu.Backdrop.Scenery;

/// <summary>A streak of 6 to 9 cells across the top of the sky, once every 25 to 45 seconds.</summary>
internal sealed class ShootingStar : IScenePart
{
    private const float Period = 35f;
    private const float Flight = 0.9f;

    public void Draw(ICellCanvas canvas, SceneLayout layout, in SceneMoment moment)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(layout);
        int turn = (int)(moment.Time / Period);

        // Each streak starts 0 to 10 seconds into its own stretch, so two are 25 to 45 seconds apart.
        float since = moment.Time - (turn * Period) - 6f - (CellHash.Value(turn, 11) * 10f);
        if (since < 0f || since > Flight)
        {
            return;
        }

        float t = since / Flight;
        int direction = CellHash.Value(turn, 12) > 0.5f ? 1 : -1;
        int startX = direction > 0 ? layout.X(0.08f + (CellHash.Value(turn, 13) * 0.45f)) : layout.X(0.45f + (CellHash.Value(turn, 13) * 0.3f));
        int startY = layout.Y(0.02f);
        int travel = (int)(t * 44f);
        int length = CellHash.Range(turn, 14, 6, 9);
        float fade = MathF.Min(1f, MathF.Min(t * 4f, (1f - t) * 3f));
        for (int k = 0; k < length; k++)
        {
            int step = travel - (k * 2);
            if (step < 0)
            {
                break;
            }

            byte a = (byte)(230f * fade * (1f - (k / (float)length)));
            canvas.Fill(startX + (direction * step), startY + (step / 4), 2, 1, new ColorRgba(214, 228, 255, a));
        }
    }
}
