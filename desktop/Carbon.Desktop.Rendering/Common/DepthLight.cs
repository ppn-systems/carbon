// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Maps.Hydrology;

namespace Carbon.Desktop.Rendering.Common;

/// <summary>
/// What the water above the diver does to the light of the scene (ADR-032 D13): the ambient light is multiplied down,
/// red first, from the top of Deep water to the abyss floor. A pure function of the water view; the lamps, the diver's
/// own light and the creatures of the deep are added on top of it in the light map.
/// </summary>
/// <param name="Factor">What the ambient light is multiplied by.</param>
/// <param name="IsSubmerged">Whether the player is under the surface; nothing changes otherwise.</param>
internal readonly record struct DepthLight(Vector3 Factor, bool IsSubmerged)
{
    private static readonly Vector3 s_top = new(0.66f, 0.90f, 0.97f);
    private static readonly Vector3 s_abyssFloor = new(0.24f, 0.42f, 0.56f);

    // No night, however black, takes the water below this: shapes stay readable against it.
    private static readonly Vector3 s_darkest = new(0.11f, 0.18f, 0.27f);

    /// <summary>Gets the light of dry land, wading and the surface: unchanged.</summary>
    public static DepthLight None { get; } = new(Vector3.One, false);

    /// <summary>Resolves the depth light for the local player's water view.</summary>
    /// <param name="water">The water view.</param>
    /// <returns>The light; <see cref="None"/> unless diving.</returns>
    public static DepthLight For(in WaterView water) =>
        water.SwimState == SwimState.Diving
            ? new DepthLight(Vector3.Lerp(s_top, s_abyssFloor, ShareOfDeep(water.Depth)), true)
            : None;

    /// <summary>Gets how far down the diveable water a depth is: 0 at the top of Deep water, 1 on the abyss floor.</summary>
    /// <param name="depth">The water depth.</param>
    /// <returns>The eased share, 0..1.</returns>
    public static float ShareOfDeep(float depth)
    {
        float t = Math.Clamp((depth - WaterDepth.DeepFrom) / (WaterDepth.MaxDepth - WaterDepth.DeepFrom), 0f, 1f);
        return t * t * (3f - (2f * t));
    }

    /// <summary>Gets the light that reaches the diver out of <paramref name="ambient"/>.</summary>
    /// <param name="ambient">The ambient light above the water.</param>
    /// <returns>The ambient light under it.</returns>
    public Vector3 Apply(Vector3 ambient) => this.IsSubmerged ? Vector3.Max(ambient * this.Factor, s_darkest) : ambient;
}
