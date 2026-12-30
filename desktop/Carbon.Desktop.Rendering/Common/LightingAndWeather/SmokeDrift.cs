// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Desktop.Rendering.Common.LightingAndWeather;

/// <summary>
/// How far a puff of smoke stands from where it left: carried by the wind for as long as it has been in the air, and
/// pushed further while a gust is over the fire it comes from, so a plume bows as the front passes. Pure and
/// allocation-free.
/// </summary>
internal static class SmokeDrift
{
    // World units a second in a wind of strength one.
    private const float Carry = 9f;
    private const float GustCarry = 14f;

    /// <summary>Gets how far east a puff is that left <paramref name="source"/> <paramref name="age"/> seconds ago.</summary>
    public static float Of(in WindField wind, Vector2 source, float age) =>
        wind.Carried(Carry + (GustCarry * wind.Gust(source)), age);
}
