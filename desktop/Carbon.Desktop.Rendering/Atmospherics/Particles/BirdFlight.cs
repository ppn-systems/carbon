// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Cells;

namespace Carbon.Desktop.Rendering.Atmospherics.Particles;

/// <summary>How a loose flock flies: where each bird is and which of its three pictures it shows.</summary>
internal static class BirdFlight
{
    public const int WingsUp = 0;
    public const int WingsLevel = 1;
    public const int WingsDown = 2;

    // Seconds of one spell of beating and gliding, and the share of it spent beating.
    private const float Spell = 5.5f;
    private const float Beating = 0.6f;
    private const float Beats = 8f;

    /// <summary>Returns how far a flock stands from its path: it circles slowly, so it turns.</summary>
    public static Vector2 Turn(float time, float phase) =>
        new(MathF.Cos((time * 0.21f) + phase) * 52f, MathF.Sin((time * 0.27f) + (phase * 1.7f)) * 26f);

    /// <summary>Returns where bird <paramref name="bird"/> flies in its flock.</summary>
    public static Vector2 Place(int flock, int bird, float time)
    {
        float side = (bird & 1) == 0 ? 1f : -1f;
        int rank = (bird + 1) / 2;
        return new Vector2(
            (-rank * 17f) + (CellHash.Range(flock + (bird * 7), 421, -5, 5) * 1f),
            (side * rank * 9f) + (MathF.Sin((time * 1.3f) + bird + flock) * 3f));
    }

    /// <summary>Returns the picture a bird shows: a few beats, then a rest on level wings.</summary>
    public static int Wing(int flock, int bird, float time)
    {
        float into = ((time / Spell) + CellHash.Value(flock + (bird * 13), 422)) % 1f;
        if (into >= Beating)
        {
            return WingsLevel;
        }

        return ((int)((time * Beats) + bird) % 4) switch
        {
            0 => WingsUp,
            2 => WingsDown,
            _ => WingsLevel,
        };
    }
}
