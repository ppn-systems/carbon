// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.App.Rendering.World;

/// <summary>
/// The course of a charge in time: the arc of the throw, the quickening of its fuse, and where everything its blast
/// throws is at an age. Cosmetic only; the same charge looks the same on every frame rate.
/// </summary>
internal static class ChargeShape
{
    /// <summary>How long a thrown charge is in the air, in seconds.</summary>
    public const float FlightSeconds = 0.45f;

    /// <summary>The last seconds of a fuse, in which the charge warns that it is about to go off.</summary>
    public const float LastSeconds = 0.6f;

    private const float ArcHeight = 44f;
    private const float SlowBlinks = 2.5f;
    private const float FastBlinks = 14f;

    /// <summary>Gets how far through its flight a charge of this age is, 0 to 1.</summary>
    public static float Flight(Vector2 from, Vector2 at, float age) =>
        Vector2.DistanceSquared(from, at) < 64f ? 1f : Math.Clamp(age / FlightSeconds, 0f, 1f);

    /// <summary>Gets how high over the ground it is; a long throw flies higher than a short one, and it hops once as it lands.</summary>
    public static float Height(Vector2 from, Vector2 at, float age)
    {
        float t = Flight(from, at, age);
        if (t < 1f)
        {
            float rise = Math.Clamp(Vector2.Distance(from, at) / 96f, 0.35f, 1f);
            return (4f * t * (1f - t) * ArcHeight * rise) + (10f * (1f - t));
        }

        float hop = (age - FlightSeconds) / 0.18f;
        return Vector2.DistanceSquared(from, at) >= 64f && hop is > 0f and < 1f ? 4f * hop * (1f - hop) * 5f : 0f;
    }

    /// <summary>Gets where the charge is over the ground.</summary>
    public static Vector2 Ground(Vector2 from, Vector2 at, float age) => Vector2.Lerp(from, at, Flight(from, at, age));

    /// <summary>
    /// Gets how often the fuse has flared by this age: its rate rises from slow to fast, so the flares crowd together as
    /// the blast nears.
    /// </summary>
    public static float Flares(float age, float fuse)
    {
        float t = MathF.Min(age, fuse);
        float length = MathF.Max(0.1f, fuse);
        return (SlowBlinks * t) + ((FastBlinks - SlowBlinks) * t * t * t / (3f * length * length));
    }

    /// <summary>A number in [0, 1) for the <paramref name="index"/>th thing of a charge: the same on every frame.</summary>
    public static float Hash(uint number, int index, int salt)
    {
        uint x = (number * 2654435761U) ^ ((uint)index * 374761393U) ^ ((uint)salt * 668265263U);
        x = (x ^ (x >> 13)) * 1274126177U;
        return (x ^ (x >> 16)) / 4294967296f;
    }
}
