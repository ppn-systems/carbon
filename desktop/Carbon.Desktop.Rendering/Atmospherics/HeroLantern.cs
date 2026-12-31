// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;

namespace Carbon.Desktop.Rendering.Atmospherics;

/// <summary>
/// The light the hero carries: a lantern, a held torch or night vision. It keeps the hero and the ground at their feet
/// readable. Cosmetic only.
/// </summary>
internal static class HeroLantern
{
    // Tighter passive aura at night so campfires, furnaces, glowing crystals, and lit interiors matter tactically (ADR-068).
    private const float PassiveRadius = 110f;
    private const float FadesInAt = 0.05f;
    private static readonly Vector2 s_offset = new(0f, -14f);

    // Straight onto the scene, the lantern that is stronger under the ground would lie on its carrier like a veil.
    private const float UnveiledShare = 0.6f;

    /// <summary>Gets the light as it is drawn: weaker under the ground where there is no light map.</summary>
    public static PlayerLightProfile Drawn(in PlayerLightProfile profile, bool lightMap, bool underground) =>
        lightMap || !underground ? profile : profile with { Intensity = profile.Intensity * UnveiledShare };

    /// <summary>
    /// Adds the light of <paramref name="profile"/> at <paramref name="player"/>. The passive aura fades in with the night;
    /// a wider light shows at any hour.
    /// </summary>
    public static void Collect(List<PointLight> lights, Vector2 player, in PlayerLightProfile profile, bool coreless, in SkyFrame sky)
    {
        ArgumentNullException.ThrowIfNull(lights);
        if (sky.Night <= FadesInAt && profile.Radius <= PassiveRadius)
        {
            return;
        }

        float flicker = profile.Flicker && !sky.ReduceFlashes
            ? 0.94f + (0.06f * MathF.Sin(sky.Time * 11.5f)) + (0.03f * MathF.Cos(sky.Time * 17.3f))
            : 1f;
        float strength = profile.Radius > PassiveRadius ? profile.Intensity : profile.Intensity * sky.Night;
        lights.Add(new PointLight(player + s_offset, profile.Radius * flicker, profile.Color, strength * flicker, coreless));
    }
}
