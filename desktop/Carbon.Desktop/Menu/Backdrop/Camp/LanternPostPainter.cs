// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Menu.Backdrop.Camp;

/// <summary>The post by the cottage that the catalog's lantern hangs from.</summary>
internal sealed class LanternPostPainter : IScenePainting
{
    private static readonly ColorRgba s_outline = new(10, 12, 22, 255);
    private static readonly ColorRgba s_wood = new(72, 50, 44, 255);
    private static readonly ColorRgba s_lit = new(112, 80, 60, 255);

    public void Paint(ICellCanvas canvas, SceneLayout layout)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(layout);
        int x = layout.LanternX;
        int ground = layout.Ground + 3;
        canvas.Fill(x - 2, ground - 35, 5, 36, s_outline);
        canvas.Fill(x - 1, ground - 34, 3, 34, s_wood);
        canvas.Fill(x - 1, ground - 34, 1, 34, s_lit);
        canvas.Fill(x - 11, ground - 36, 14, 4, s_outline);
        canvas.Fill(x - 10, ground - 35, 12, 2, s_wood);
        canvas.Fill(x - 10, ground - 35, 12, 1, s_lit);
        canvas.Fill(x - 8, ground - 33, 1, 3, s_outline);
    }
}
