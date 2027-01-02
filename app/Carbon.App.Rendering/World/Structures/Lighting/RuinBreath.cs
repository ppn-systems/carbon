// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.App.Rendering.World.Structures.Lighting;

/// <summary>
/// The one thing of a ruin that moves: its embers breathe, very slowly, and hold still with reduced motion or reduced
/// flashes.
/// </summary>
internal static class RuinBreath
{
    /// <summary>How far the glow swells and sinks, as a share of itself.</summary>
    public const float Depth = 0.12f;

    /// <summary>Radians of a breath in a second: one in about nine seconds.</summary>
    public const float Pace = 0.7f;

    /// <summary>Gets how strong an ember is now, 1 when still.</summary>
    public static float Of(float time, float seed, bool still) => still ? 1f : 1f + (Depth * MathF.Sin((time * Pace) + (seed * MathF.Tau)));
}
