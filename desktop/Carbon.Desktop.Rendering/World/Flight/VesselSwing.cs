// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Rendering.World.Flight;

/// <summary>The slow swing of the balloon as one body, and what hangs from it a moment behind: a pure function of time.</summary>
internal static class VesselSwing
{
    private const float Rate = 2.7f;
    private const float Width = 3f;

    // Seconds what hangs from the basket is behind the body.
    private const float Behind = 0.22f;

    /// <summary>Returns the cells the body stands to the side at <paramref name="time"/>.</summary>
    public static int Sway(float time) => (int)MathF.Round(Width * MathF.Sin(time * Rate));

    /// <summary>Returns the cells the envelope leans.</summary>
    public static int Lean(float time)
    {
        float swing = MathF.Sin(time * Rate);
        return MathF.Abs(swing) > 0.45f ? MathF.Sign(swing) : 0;
    }

    /// <summary>Returns the cells what hangs stands behind the body: where it was a moment ago, seen from where it is.</summary>
    public static int Trail(float time) => Sway(MathF.Max(0f, time - Behind)) - Sway(time);
}
