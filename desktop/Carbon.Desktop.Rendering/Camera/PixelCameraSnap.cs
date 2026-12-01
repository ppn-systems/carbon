// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Desktop.Rendering.Camera;

/// <summary>
/// Snaps the camera's view to the low-resolution pixel grid in pixel-art mode (ADR-051). Only the view matrix uses the
/// snapped position: simulation and input keep the true camera position.
/// </summary>
public static class PixelCameraSnap
{
    /// <summary>
    /// Gets the camera position rounded so that its screen-space translation (<c>position × zoom</c>) is a whole number of
    /// low-resolution pixels. Returns <paramref name="position"/> unchanged when <paramref name="pixelScale"/> is 1 or less.
    /// </summary>
    /// <param name="position">The true camera position in world units.</param>
    /// <param name="zoom">The camera zoom (full-resolution pixels per world unit).</param>
    /// <param name="pixelScale">The low-resolution down-scale (1 = off).</param>
    /// <returns>The snapped camera position in world units.</returns>
    public static Vector2 SnapPosition(Vector2 position, float zoom, int pixelScale)
    {
        if (pixelScale <= 1 || zoom <= 0f)
        {
            return position;
        }

        float step = pixelScale / zoom;
        return new Vector2(
            MathF.Round(position.X / step, MidpointRounding.AwayFromZero) * step,
            MathF.Round(position.Y / step, MidpointRounding.AwayFromZero) * step);
    }
}
