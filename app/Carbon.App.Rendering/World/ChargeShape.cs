// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.App.Rendering.World;

/// <summary>
/// The course of a charge in time: the quickening of its fuse, and where everything its blast flings is at an age. Cosmetic only; the same charge looks the same on every frame rate.
/// </summary>
internal static class ChargeShape
{
    /// <summary>The last seconds of a fuse, in which the charge warns that it is about to go off.</summary>
    public const float LastSeconds = 0.6f;

    private const float SlowBlinks = 2.5f;
    private const float FastBlinks = 14f;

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
