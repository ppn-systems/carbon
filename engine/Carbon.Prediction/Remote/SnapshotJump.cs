// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Prediction.Remote;

/// <summary>
/// Tells a jump from a movement: two snapshots farther apart than any movement could cover in their time were not walked
/// between, and are not blended.
/// </summary>
public static class SnapshotJump
{
    /// <summary>World units per second no movement of the shipped configs comes near.</summary>
    public const float Speed = 1200f;

    /// <summary>Distance below which two snapshots are blended however close in time they are; a dash lands within it.</summary>
    public const float LeastDistance = 160f;

    /// <summary>Whether a figure at <paramref name="from"/> was set at <paramref name="to"/> rather than moving there.</summary>
    public static bool Is(Vector2 from, Vector2 to, double seconds)
    {
        float reach = MathF.Max(LeastDistance, (float)(Speed * seconds));
        return Vector2.DistanceSquared(from, to) > reach * reach;
    }
}
