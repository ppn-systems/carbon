// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Rendering.World.Boats;

/// <summary>
/// How a hull moves on the water: the bob at rest, the lifted bow under way, the stern that dips first on starting, the
/// settling on stopping and the heel of a turn. Pure functions of times; every amount is in art cells.
/// </summary>
internal static class BoatSway
{
    public const float BobSeconds = 2.6f;
    public const float StartSeconds = 0.35f;
    public const float SettleSeconds = 0.3f;
    public const float HeelSeconds = 0.5f;

    /// <summary>Gets how far the hull sits below its rest at <paramref name="time"/>: one cell, not at all under way.</summary>
    public static float Bob(float time, float underway) =>
        (0.5f - (0.5f * MathF.Cos(MathF.Tau * time / BobSeconds))) * (1f - underway);

    /// <summary>Gets how far the bow stands above the stern.</summary>
    /// <param name="underway">0 at rest, 1 under way.</param>
    /// <param name="startAge">Seconds since the boat set off.</param>
    /// <param name="stopAge">Seconds since it stopped.</param>
    public static float Bow(float underway, float startAge, float stopAge)
    {
        float lift = underway;
        if (startAge is >= 0f and < StartSeconds)
        {
            lift += MathF.Sin(MathF.PI * startAge / StartSeconds); // the stern digs in first
        }

        if (stopAge is >= 0f and < SettleSeconds)
        {
            lift -= 0.6f * MathF.Sin(MathF.PI * stopAge / SettleSeconds); // and the bow nods as it settles
        }

        return lift;
    }

    /// <summary>Gets the heel of a turn: one cell away from the turn, and back.</summary>
    /// <param name="turnAge">Seconds since the turn.</param>
    /// <param name="side">1 for a turn to starboard, -1 to port.</param>
    public static float Heel(float turnAge, float side) =>
        turnAge is >= 0f and < HeelSeconds ? -side * MathF.Sin(MathF.PI * turnAge / HeelSeconds) : 0f;
}
