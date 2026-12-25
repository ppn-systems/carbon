// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Desktop.Rendering.World.Fishing;

/// <summary>How the float moves: its flight out, its bob, its going under and its way back.</summary>
internal static class FishingFloat
{
    public const float FlightSeconds = 0.3f;
    public const float ReelSeconds = 0.2f;
    public const float CatchSeconds = 0.35f;

    /// <summary>The seconds of one bob of a waiting float.</summary>
    public const float BobSeconds = 1.3f;

    private const float FlightArc = 26f;
    private const float LeapArc = 30f;

    /// <summary>Gets the point of a cast <paramref name="p"/> (0 to 1) of the way from the rod's tip to the water.</summary>
    public static Vector2 Cast(Vector2 tip, Vector2 water, float p) => Arc(tip, water, p, FlightArc);

    /// <summary>Gets the point of a catch <paramref name="p"/> of the way from the water into the hands.</summary>
    public static Vector2 Leap(Vector2 water, Vector2 hands, float p) => Arc(water, hands, p, LeapArc);

    /// <summary>Gets the cells a waiting float stands below the water's point: one, every other half bob.</summary>
    public static int Bob(float time) => (int)MathF.Floor(time / (BobSeconds * 0.5f)) % 2 == 0 ? 0 : 1;

    /// <summary>Gets the cells a taken float is under, jerking around three.</summary>
    public static int Dip(float age) => 3 + ((int)MathF.Floor(age * 14f) % 2);

    private static Vector2 Arc(Vector2 from, Vector2 to, float p, float height)
    {
        p = Math.Clamp(p, 0f, 1f);
        return Vector2.Lerp(from, to, p) + new Vector2(0f, -height * MathF.Sin(MathF.PI * p));
    }
}
