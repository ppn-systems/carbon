// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Maps.Environment;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Underground;

/// <summary>
/// The light that falls down a cave's way out: the clear light of the hour outside (<see cref="SkyLightRule"/>), as bright
/// as it can be shown, so white at noon, amber at dusk and moon blue at night. A pure function of the hour.
/// </summary>
internal static class OutsideDaylight
{
    /// <summary>Gets its colour at an hour of the day.</summary>
    public static ColorRgba ColorAt(float hour)
    {
        Vector3 light = Outside(hour);
        float peak = MathF.Max(light.X, MathF.Max(light.Y, light.Z));
        light /= peak;
        return new ColorRgba((byte)(light.X * 255f), (byte)(light.Y * 255f), (byte)(light.Z * 255f));
    }

    /// <summary>Gets how strong it is at an hour: fullest by day, half as strong in the night.</summary>
    public static float StrengthAt(float hour) => float.Lerp(0.85f, 0.5f, SkyLightRule.NightDepthAt(hour));

    private static Vector3 Outside(float hour) =>
        SkyLightRule.For(new SkyConditions(
            WorldKind.Overworld, hour, MoonPhase.FullMoon, NightEventKind.None, NightEventPhase.None, 0f, false, 0f, false)).ClearAmbient;
}
