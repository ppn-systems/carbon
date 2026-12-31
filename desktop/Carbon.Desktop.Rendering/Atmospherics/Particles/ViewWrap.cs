// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Atmospherics.Particles;

/// <summary>
/// Keeps what falls in the world, not on the screen: a drop stays where its motion takes it while the camera moves or
/// zooms, and only one that has left the window is brought back into it.
/// </summary>
internal static class ViewWrap
{
    /// <summary>
    /// Gets where a drop is: its home plus the way it has made. One that has left <paramref name="window"/> gets a new
    /// home inside it — and, when it left above or below, a new place across it, so that a wider view fills.
    /// </summary>
    /// <param name="home">The drop's place when it had made no way; changed only when it left the window.</param>
    /// <param name="way">How far it has moved.</param>
    /// <param name="turn">How often it has started again.</param>
    /// <param name="drop">Which drop.</param>
    /// <param name="window">The view with its margin, in world units.</param>
    public static Vector2 Hold(ref (double X, double Y) home, (double X, double Y) way, ref int turn, int drop, in RectangleF window)
    {
        double x = home.X + way.X;
        double y = home.Y + way.Y;
        bool aside = x < window.X || x >= window.X + window.Width;
        bool past = y < window.Y || y >= window.Y + window.Height;
        if (aside || past)
        {
            if (past)
            {
                turn++;
                x = window.X + (AmbientAnimator.Hash01(65u + ((uint)turn * 2654435761u), drop) * window.Width);
                y = window.Y + Mod(y - window.Y, window.Height);
            }
            else
            {
                x = window.X + Mod(x - window.X, window.Width);
            }

            home = (x - way.X, y - way.Y);
        }

        return new Vector2((float)x, (float)y);
    }

    private static double Mod(double value, double size)
    {
        double rest = value % size;
        return rest < 0d ? rest + size : rest;
    }
}
