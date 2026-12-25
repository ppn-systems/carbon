// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>The fall of a dropped item: an arc from the side, then two small bounces, then its beam rises.</summary>
internal static class LootMotion
{
    public const float ArcSeconds = 0.32f;
    public const float FirstBounceSeconds = 0.12f;
    public const float SecondBounceSeconds = 0.08f;
    public const float BeamSeconds = 0.2f;

    public const float ArcHeight = 14f;
    public const float ArcSideways = 10f;
    public const float FirstBounceHeight = 4f;
    public const float SecondBounceHeight = 1.5f;

    /// <summary>The pose <paramref name="age"/> seconds after the drop, coming from <paramref name="side"/> (-1 or 1).</summary>
    public static LootPose Sample(float age, float side)
    {
        if (age < ArcSeconds)
        {
            float t = Math.Max(0f, age) / ArcSeconds;
            return new LootPose(new Vector2(side * ArcSideways * (1f - t), -Hop(t, ArcHeight)), 0f, false);
        }

        float after = age - ArcSeconds;
        float height = after < FirstBounceSeconds
            ? Hop(after / FirstBounceSeconds, FirstBounceHeight)
            : after < FirstBounceSeconds + SecondBounceSeconds
                ? Hop((after - FirstBounceSeconds) / SecondBounceSeconds, SecondBounceHeight)
                : 0f;
        return new LootPose(new Vector2(0f, -height), Math.Min(1f, after / BeamSeconds), true);
    }

    private static float Hop(float t, float height) => 4f * height * t * (1f - t);
}
