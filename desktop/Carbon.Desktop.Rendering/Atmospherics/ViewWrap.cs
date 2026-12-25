// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Atmospherics;

/// <summary>
/// Places what falls in the world, not on the screen: a point of the endless world is shown at its copy that lies in the
/// window, so it stays where it is while the camera moves.
/// </summary>
internal static class ViewWrap
{
    /// <summary>Gets the copy of (<paramref name="x"/>, <paramref name="y"/>) inside <paramref name="window"/>.</summary>
    public static Vector2 Into(double x, double y, in RectangleF window) =>
        new(window.X + (float)Mod(x - window.X, window.Width), window.Y + (float)Mod(y - window.Y, window.Height));

    private static double Mod(double value, double size)
    {
        double rest = value % size;
        return rest < 0d ? rest + size : rest;
    }
}
