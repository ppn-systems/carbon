// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Activities;

namespace Carbon.Desktop.Rendering.World;

/// <summary>
/// Where a firework's cells are at an age, from the age alone: it rises for <see cref="FireworkView.RiseSeconds"/>, then
/// <see cref="Sparks"/> sparks fly out, fall and go out cluster by cluster.
/// </summary>
internal static class FireworkShape
{
    public const float BurstSeconds = 1.7f;
    public const float RiseHeight = 96f;
    public const int Sparks = 28;
    public const int TrailCells = 5;
    public const int TailCells = 2;
    public const float LightSeconds = 0.4f;
    public const float LightRadius = 260f;
    public const float LightIntensity = 0.5f;

    private const int Clusters = 4;
    private const float FirstOut = 0.7f;
    private const float Sag = 30f;

    /// <summary>Gets the strength of the light the burst gives.</summary>
    public static float Light(float age)
    {
        float since = age - FireworkView.RiseSeconds;
        return since >= 0f && since < LightSeconds ? LightIntensity * (1f - (since / LightSeconds)) : 0f;
    }

    /// <summary>Gets cell <paramref name="index"/> of the rising trail, 0 its head, above the launch point.</summary>
    public static Vector2 Trail(Vector2 launch, float age, int index)
    {
        float rise = Math.Clamp(age / FireworkView.RiseSeconds, 0f, 1f);
        float height = RiseHeight * rise * (2f - rise);

        // The trail shortens as the rocket slows.
        return launch - new Vector2(0f, MathF.Max(0f, height - (index * 6f * (1f - rise))));
    }

    /// <summary>Gets how far through its burst a firework is, from 0 to 1.</summary>
    public static float Burst(float age) => Math.Clamp((age - FireworkView.RiseSeconds) / BurstSeconds, 0f, 1f);

    /// <summary>Gets spark <paramref name="index"/> at <paramref name="t"/> of the burst.</summary>
    public static Vector2 Spark(Vector2 launch, byte kind, int index, float t)
    {
        float spread = 1f - ((1f - t) * (1f - t) * (1f - t));
        (float sin, float cos) = MathF.SinCos((index * MathF.Tau / Sparks) + (kind * 0.37f));
        float reach = (index & 1) == 0 ? 62f : 40f;
        return launch + new Vector2(cos * reach * spread, (sin * reach * spread) - RiseHeight + (Sag * t * t));
    }

    /// <summary>Gets how opaque spark <paramref name="index"/> is: whole, then half, then out, each cluster at its own time.</summary>
    public static float Opacity(int index, float t)
    {
        float goneAt = FirstOut + (index * 7 % Clusters * (1f - FirstOut) / (Clusters - 1));
        return t >= goneAt ? 0f : t >= goneAt - 0.15f ? 0.5f : 1f;
    }
}
