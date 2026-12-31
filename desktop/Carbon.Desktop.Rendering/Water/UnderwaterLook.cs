// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Common;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Hydrology;

namespace Carbon.Desktop.Rendering.Water;

/// <summary>
/// The veil of water over the view from the local player's place in it (ADR-032 D13). It only colours the water: the
/// dark of the deep is light (<see cref="DepthLight"/>). A thin tint everywhere, a blue fog closing in from the screen
/// edge and shafts of daylight above the abyss, all of it only while diving. A pure function of the water view
/// and the hour, so it is testable without a GPU.
/// </summary>
/// <param name="Tint">The full-screen water colour; its alpha is the tint's opacity.</param>
/// <param name="Fog">The fog colour; its alpha is the opacity at the screen edge (0 = no fog).</param>
/// <param name="ClearRadiusFraction">Radius of the clear view as a fraction of the screen's half diagonal.</param>
/// <param name="ShaftStrength">How strongly daylight falls in shafts from the surface, 0..1.</param>
internal readonly record struct UnderwaterLook(
    ColorRgba Tint,
    ColorRgba Fog,
    float ClearRadiusFraction,
    float ShaftStrength)
{
    private static readonly Vector3 s_shallowTint = new(18f, 96f, 111f);
    private static readonly Vector3 s_abyssTint = new(12f, 62f, 88f);
    private static readonly Vector3 s_dayFog = new(16f, 62f, 92f);
    private static readonly Vector3 s_nightFog = new(7f, 27f, 42f);

    /// <summary>Gets the look above the surface: nothing is drawn.</summary>
    public static UnderwaterLook None { get; } = new(default, default, 1f, 0f);

    /// <summary>Gets whether the filter draws anything.</summary>
    public bool IsVisible => this.Tint.A > 0;

    /// <summary>Resolves the look for the local player's water view.</summary>
    /// <param name="water">The water view.</param>
    /// <param name="night">How far into the night it is: 0 by day, 1 at midnight.</param>
    /// <returns>The look; <see cref="None"/> unless diving.</returns>
    public static UnderwaterLook For(in WaterView water, float night)
    {
        // At the surface nothing is drawn on the screen: the water is in the world.
        if (water.SwimState != SwimState.Diving)
        {
            return None;
        }

        float down = DepthLight.ShareOfDeep(water.Depth);
        float nightShare = Math.Clamp(night, 0f, 1f);

        // The shafts thin out over the last of the deep water and are gone where the abyss begins.
        float aboveAbyss = Math.Clamp((WaterDepth.AbyssFrom - water.Depth) / (0.3f * (WaterDepth.AbyssFrom - WaterDepth.DeepFrom)), 0f, 1f);
        return new UnderwaterLook(
            Rgb(Vector3.Lerp(s_shallowTint, s_abyssTint, down), 30f + (30f * down)),
            Rgb(Vector3.Lerp(s_dayFog, s_nightFog, nightShare), 140f + (65f * down)),
            0.66f - (0.28f * down),
            aboveAbyss * (1f - nightShare));
    }

    private static ColorRgba Rgb(Vector3 color, float alpha) =>
        new((byte)MathF.Round(color.X), (byte)MathF.Round(color.Y), (byte)MathF.Round(color.Z), (byte)MathF.Round(alpha));
}
