// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Menu.Backdrop.Scenery;

/// <summary>Three flat bands of mist between the two rows of pines, drifting at their own pace.</summary>
internal sealed class MistBands : IScenePart
{
    private static readonly ColorRgba s_mist = new(40, 52, 92, 92);
    private static readonly (int Up, float Speed, int Seed)[] s_bands = [(17, 1.4f, 5), (11, -1.0f, 31), (5, 0.7f, 57)];

    public void Draw(ICellCanvas canvas, SceneLayout layout, in SceneMoment moment)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(layout);
        int span = layout.Columns + 120;
        foreach ((int up, float speed, int seed) in s_bands)
        {
            int drift = (int)(moment.Time * speed);
            for (int i = 0; i < 5; i++)
            {
                int length = CellHash.Range(seed, i, 50, 100);
                int x = Mod((i * span / 5) + CellHash.Range(seed, i + 8, 0, 40) + drift, span) - 90;
                int y = layout.Horizon - up;
                canvas.Span(x + 12, x + length - 16, y - 1, s_mist);
                canvas.Span(x, x + length, y, s_mist);
                canvas.Span(x + 6, x + length - 7, y + 1, s_mist);
            }
        }
    }

    private static int Mod(int a, int n) => ((a % n) + n) % n;
}
