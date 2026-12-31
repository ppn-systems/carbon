// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Settings.Diagnostics;

/// <summary>Where the ping line stands: the middle of the screen's top edge. The top-centre cards start under it.</summary>
internal static class PingLinePlace
{
    private const float Top = 4f;

    /// <summary>Gets the lowest line the ping reaches.</summary>
    public static float Foot => Top + PingChip.Height;

    /// <summary>Gets the line on a canvas <paramref name="viewportWidth"/> wide.</summary>
    public static RectangleF Rect(int viewportWidth) =>
        new(MathF.Floor((viewportWidth - PingChip.Width) * 0.5f), Top, PingChip.Width, PingChip.Height);
}
