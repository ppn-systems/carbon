// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Hydrology;

namespace Carbon.Desktop.Rendering.Water;

/// <summary>
/// The veil of water over the view from the local player's place in it (ADR-032 D13). It only colours the water: the
/// dark of the deep is light (<see cref="DepthLight"/>). A thin tint everywhere, a blue fog closing in from the screen
/// edge while diving, caustics on the surface and shafts of daylight above the abyss. A pure function of the water view
/// and the hour, so it is testable without a GPU.
/// </summary>
/// <param name="Tint">The full-screen water colour; its alpha is the tint's opacity.</param>
/// <param name="Fog">The fog colour; its alpha is the opacity at the screen edge (0 = no fog).</param>
/// <param name="ClearRadiusFraction">Radius of the clear view as a fraction of the screen's half diagonal.</param>
/// <param name="CausticsAlpha">Opacity of the drifting light caustics, 0..255 (surface only).</param>
/// <param name="ShaftStrength">How strongly daylight falls in shafts from the surface, 0..1.</param>
/// <param name="IsSubmerged">Whether the player is under the surface (diving), which also draws rising bubbles.</param>
internal readonly record struct UnderwaterLook(
    ColorRgba Tint,
    ColorRgba Fog,
    float ClearRadiusFraction,
    byte CausticsAlpha,
    float ShaftStrength,
    bool IsSubmerged)
{
    private static readonly Vector3 s_shallowTint = new(18f, 96f, 111f);
    private static readonly Vector3 s_abyssTint = new(10f, 51f, 72f);
    private static readonly Vector3 s_dayFog = new(12f, 47f, 66f);
    private static readonly Vector3 s_nightFog = new(7f, 27f, 42f);

    /// <summary>Gets the look of dry land and wading: nothing is drawn.</summary>
    public static UnderwaterLook None { get; } = new(default, default, 1f, 0, 0f, false);

    /// <summary>Gets whether the filter draws anything.</summary>
    public bool IsVisible => this.Tint.A > 0;

    /// <summary>Resolves the look for the local player's water view.</summary>
    /// <param name="water">The water view.</param>
    /// <param name="night">How far into the night it is: 0 by day, 1 at midnight.</param>
    /// <returns>The look; <see cref="None"/> on land and while wading.</returns>
    public static UnderwaterLook For(in WaterView water, float night)
    {
        if (water.SwimState == SwimState.Swimming)
        {
            // Head above the surface: a light tint and the caustics on the water, no fog.
            float surface = Math.Clamp((water.Depth - WaterDepth.MediumFrom) / (WaterDepth.DeepFrom - WaterDepth.MediumFrom), 0f, 1f);
            return new UnderwaterLook(Rgb(s_shallowTint, 24f + (6f * surface)), default, 1f, 60, 0f, false);
        }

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
            0,
            aboveAbyss * (1f - nightShare),
            true);
    }

    private static ColorRgba Rgb(Vector3 color, float alpha) =>
        new((byte)MathF.Round(color.X), (byte)MathF.Round(color.Y), (byte)MathF.Round(color.Z), (byte)MathF.Round(alpha));
}
