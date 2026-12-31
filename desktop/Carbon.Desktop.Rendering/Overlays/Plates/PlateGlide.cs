// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Skin;

namespace Carbon.Desktop.Rendering.Overlays.Plates;

/// <summary>How a plate moves to a new place: in 120 ms, easing out; with reduced motion it jumps.</summary>
internal static class PlateGlide
{
    /// <summary>Seconds a move takes.</summary>
    public const float Seconds = 0.12f;

    /// <summary>Gets where a plate is <paramref name="moving"/> seconds into its move, on whole pixels.</summary>
    public static Vector2 At(Vector2 from, Vector2 to, float moving, bool reduceMotion)
    {
        if (reduceMotion || moving >= Seconds)
        {
            return to;
        }

        Vector2 at = Vector2.Lerp(from, to, UiMotion.EaseOutCubic(MathF.Max(0f, moving) / Seconds));
        return new Vector2(MathF.Round(at.X), MathF.Round(at.Y));
    }
}
