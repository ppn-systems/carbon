// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Sky;

/// <summary>One star of the title and of the flight, in one of three sizes.</summary>
internal static class StarCells
{
    /// <summary>Returns the size of a star from a scatter value of 0 to 1: most are faint, few are large.</summary>
    public static StarSize SizeAt(float scatter) =>
        scatter > 0.9f ? StarSize.Large : scatter > 0.62f ? StarSize.Middle : StarSize.Faint;

    /// <summary>
    /// Draws a star on cell (x, y) at a brightness of 0 to 1; <paramref name="warm"/> gives a middle one a warm tone.
    /// </summary>
    public static void Draw(ICellCanvas canvas, int x, int y, StarSize size, bool warm, float brightness)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        byte a = (byte)(255f * brightness);
        switch (size)
        {
            case StarSize.Large:
                canvas.Dot(x, y, new ColorRgba(235, 242, 255, a));
                ColorRgba arm = new(150, 170, 226, (byte)(190f * brightness));
                canvas.Dot(x - 1, y, arm);
                canvas.Dot(x + 1, y, arm);
                canvas.Dot(x, y - 1, arm);
                canvas.Dot(x, y + 1, arm);
                break;
            case StarSize.Middle:
                canvas.Dot(x, y, warm ? new ColorRgba(255, 226, 190, a) : new ColorRgba(206, 220, 255, a));
                break;
            case StarSize.Faint:
            default:
                canvas.Dot(x, y, new ColorRgba(126, 142, 196, (byte)(200f * brightness)));
                break;
        }
    }
}
