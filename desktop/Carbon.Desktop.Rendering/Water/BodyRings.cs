// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Desktop.Rendering.Water;

/// <summary>
/// The rings a body in the water sends out: one every 0.9 s while it moves and every 2.4 s at rest, each alive 1.1 s,
/// never more than two. A pure function of time and state.
/// </summary>
internal static class BodyRings
{
    public const int Most = 2;
    public const float MovingEvery = 0.9f;
    public const float RestingEvery = 2.4f;
    public const float Seconds = 1.1f;

    /// <summary>Arcs a ring is broken into.</summary>
    public const int Arcs = 4;

    /// <summary>The share of its quarter an arc covers.</summary>
    public const float ArcShare = 0.6f;

    private const float Strength = 0.66f;
    private const float StillSpread = 0.35f;

    /// <summary>Writes the rings alive now into <paramref name="into"/> and returns how many.</summary>
    public static int Resolve(float time, uint seed, bool moving, bool still, Span<BodyRing> into)
    {
        if (still)
        {
            into[0] = new BodyRing(StillSpread, Strength * 0.5f);
            return 1;
        }

        float every = moving ? MovingEvery : RestingEvery;
        float age = (time + (seed % 13 * 0.19f)) % every;
        int count = 0;
        while (age < Seconds && count < Most)
        {
            float spread = age / Seconds;
            into[count++] = new BodyRing(spread, Strength * (1f - (spread * spread)));
            age += every;
        }

        return count;
    }

    /// <summary>
    /// Gets where arc <paramref name="index"/> of a ring starts and how far it sweeps (screen angles). The first two lie
    /// on the near side of the body, the last two beyond it.
    /// </summary>
    public static (float From, float Sweep) Arc(int index)
    {
        float quarter = MathF.PI * 0.5f;
        return ((index * quarter) + (quarter * (1f - ArcShare) * 0.5f), quarter * ArcShare);
    }

    /// <summary>Gets the half axes of a ring around a body of this half width: an ellipse of 2 to 1.</summary>
    public static Vector2 Radii(float halfWidth, float spread)
    {
        float across = halfWidth * (1f + (1.1f * spread));
        return new Vector2(across, across * 0.5f);
    }
}
