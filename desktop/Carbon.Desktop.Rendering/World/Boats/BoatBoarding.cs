// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Ui.Skin;

namespace Carbon.Desktop.Rendering.World.Boats;

/// <summary>
/// Getting into a boat and out of it, 0.22 s: the hull rises from the water with a ring while the sailor hops, stepping
/// off runs it backwards. It answers when and how strong; it draws nothing.
/// </summary>
/// <param name="Rise">How much of the hull has risen, 0 to 1.</param>
/// <param name="Hop">The sailor's height over their place, in world units.</param>
/// <param name="Ring">How far the ring on the water has spread, 0 to 1, or negative.</param>
internal readonly record struct BoatBoarding(float Rise, float Hop, float Ring)
{
    public const float Seconds = 0.22f;
    public const float ReducedSeconds = 0.15f;
    private const float RingSeconds = 0.4f;
    private const float HopHeight = 9f;

    /// <summary>A sailor who is simply on board.</summary>
    public static BoatBoarding Aboard => new(1f, 0f, -1f);

    /// <summary>Gets whether a change of this age is still to be seen.</summary>
    public static bool Plays(float age, bool reduceMotion) => age >= 0f && age < (reduceMotion ? ReducedSeconds : RingSeconds);

    /// <summary>Gets the moment of getting in, or out, <paramref name="age"/> seconds ago.</summary>
    public static BoatBoarding Of(float age, bool leaving, bool reduceMotion)
    {
        float p = Math.Clamp(age / (reduceMotion ? ReducedSeconds : Seconds), 0f, 1f);
        float rise = leaving ? 1f - p : p;
        if (reduceMotion)
        {
            return new BoatBoarding(rise, 0f, -1f); // only the hull fades
        }

        float ring = age / RingSeconds;
        return new BoatBoarding(UiMotion.EaseOutCubic(rise), MathF.Sin(MathF.PI * p) * HopHeight, ring < 1f ? ring : -1f);
    }
}
