// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;

namespace Carbon.Desktop.Rendering.World.Flight;

/// <summary>How a moored balloon moves: it bobs by at most two cells and leans at most two with the wind.</summary>
/// <param name="Bob">Cells it stands above its resting height; negative is below.</param>
/// <param name="Lean">Cells the crown stands downwind of the skirt.</param>
internal readonly record struct DockedBalloonMotion(int Bob, int Lean)
{
    public const int Travel = 2;

    /// <summary>Returns the motion at a moment; a still balloon (reduced motion, the low preset) rests.</summary>
    public static DockedBalloonMotion At(float time, Vector2 anchor, float rain, bool still)
    {
        if (still)
        {
            return default;
        }

        float phase = (anchor.X * 0.03f) + (anchor.Y * 0.02f);
        int bob = (int)MathF.Round(Travel * MathF.Sin((time * (1.5f + (0.6f * rain))) + phase));
        float push = WindField.Strength(time, rain) * (0.3f + (1.7f * WindField.Gust(time, anchor)));
        return new DockedBalloonMotion(bob, Math.Clamp((int)MathF.Round(push), 0, Travel));
    }
}
