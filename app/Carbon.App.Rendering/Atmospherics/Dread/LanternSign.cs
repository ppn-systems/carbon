// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.World.Exploration;
using Carbon.App.Rendering.Common.LightingAndWeather;

namespace Carbon.App.Rendering.Atmospherics.Dread;

/// <summary>The carried light sinks low for a breath and comes back.</summary>
internal static class LanternSign
{
    private const float Sinks = 0.55f;

    /// <summary>Gets the carried light as the sign leaves it.</summary>
    public static PlayerLightProfile Of(in PlayerLightProfile light, in Sign sign)
    {
        float low = MathF.Sin(Math.Clamp(sign.Age / sign.Seconds, 0f, 1f) * MathF.PI);
        return light with
        {
            Intensity = light.Intensity * (1f - (Sinks * low)),
            Radius = light.Radius * (1f - (0.25f * low)),
        };
    }
}
