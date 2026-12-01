// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Rendering.VectorArt.Animation;

/// <summary>
/// Pure ease-out-back fade and scale-in for a monster that has just entered the Area of Interest.
/// </summary>
public static class MonsterSpawnPose
{
    /// <summary>Length of the fade-in, in seconds.</summary>
    public const float DurationSeconds = 0.25f;

    /// <summary>Scale at the start of the fade-in.</summary>
    public const float StartScale = 0.85f;

    private const float BackOvershoot = 1.70158f;
    private const float BackOvershootPlusOne = BackOvershoot + 1f;

    /// <summary>Samples the fade-in for an entity that has been visible for <paramref name="ageSeconds"/>.</summary>
    /// <returns>
    /// <c>Opacity</c> clamped to 0..1 and <c>Scale</c> easing from <see cref="StartScale"/> to 1 (may overshoot slightly).
    /// </returns>
    public static (float Opacity, float Scale) Sample(float ageSeconds)
    {
        if (ageSeconds >= DurationSeconds)
        {
            return (1f, 1f);
        }

        if (ageSeconds <= 0f)
        {
            return (0f, StartScale);
        }

        float x = (ageSeconds / DurationSeconds) - 1f;
        float eased = 1f + (BackOvershootPlusOne * x * x * x) + (BackOvershoot * x * x);
        return (Math.Clamp(eased, 0f, 1f), StartScale + ((1f - StartScale) * eased));
    }
}
