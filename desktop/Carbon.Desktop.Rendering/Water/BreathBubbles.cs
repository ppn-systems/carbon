// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Desktop.Rendering.Water;

/// <summary>
/// What leaves a diver's mouth: three bubbles of one or two art pixels every two seconds, rising and fading. A pure
/// function of the time.
/// </summary>
internal static class BreathBubbles
{
    public const int Most = 3;
    public const float Every = 2f;

    private const float Between = 0.22f;
    private const float Seconds = 1.3f;
    private const float Climb = 22f;

    /// <summary>Writes the bubbles in the water now into <paramref name="into"/> and returns how many.</summary>
    public static int Resolve(float time, uint seed, bool still, Span<Bubble> into)
    {
        float now = still ? 0.75f : (time + (seed % 11 * 0.23f)) % Every;
        int count = 0;
        for (int i = 0; i < Most; i++)
        {
            float age = now - (i * Between);
            if (age < 0f || age >= Seconds)
            {
                continue;
            }

            float p = age / Seconds;
            float wobble = MathF.Sin((p * 9f) + (i * 2.1f)) * 2f;
            into[count++] = new Bubble(
                new Vector2(wobble + ((i - 1) * 2f), -Climb * p),
                i == 1 || p > 0.6f ? 2 : 1,
                (1f - (p * p)) * (still ? 0.5f : 1f));
        }

        return count;
    }
}
