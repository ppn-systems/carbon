// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Rendering.World.Boats;

/// <summary>
/// The stroke of the oars, which follows the distance as a gallop does: blades in the water for its first 55 %, then
/// feathered and forward. A pure function of how far the boat has gone.
/// </summary>
internal static class BoatStroke
{
    /// <summary>World units one stroke covers.</summary>
    public const float Length = 46f;

    /// <summary>Share of a stroke the blades spend in the water.</summary>
    public const float InWater = 0.55f;

    /// <summary>Share of a stroke the drops fall for, after the blades leave the water.</summary>
    public const float Dripping = 0.25f;

    /// <summary>Gets how far into a stroke a boat is, 0 to 1.</summary>
    public static float Phase(float distance)
    {
        float strokes = distance / Length;
        return strokes - MathF.Floor(strokes);
    }

    /// <summary>Gets how long ago the blades left the water, 0 to 1 while their drops fall, else negative.</summary>
    public static float Drip(float phase)
    {
        float age = (phase - InWater) / Dripping;
        return age is >= 0f and < 1f ? age : -1f;
    }
}
