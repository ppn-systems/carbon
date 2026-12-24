// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Graphics.Animation.Directions;

/// <summary>
/// Provides extension and utility methods for directional calculations and conversions.
/// </summary>
public static class DirectionExtensions
{
    private const float InvSqrt2 = 0.70710678f;

    /// <summary>
    /// Converts a 2D velocity or heading vector into the closest <see cref="Direction8"/>.
    /// </summary>
    /// <param name="vector">The movement or facing vector.</param>
    /// <param name="fallback">The fallback direction returned if the vector magnitude is near zero.</param>
    /// <returns>The closest 8-way directional heading.</returns>
    public static Direction8 FromVector(Vector2 vector, Direction8 fallback = Direction8.South)
    {
        if (vector.LengthSquared() < 0.0001f)
        {
            return fallback;
        }

        float deg = MathF.Atan2(vector.Y, vector.X) * (180f / MathF.PI);
        if (deg < 0f)
        {
            deg += 360f;
        }

        int octant = (int)MathF.Floor((deg + 22.5f) / 45f) % 8;
        return octant switch
        {
            0 => Direction8.East,
            1 => Direction8.SouthEast,
            2 => Direction8.South,
            3 => Direction8.SouthWest,
            4 => Direction8.West,
            5 => Direction8.NorthWest,
            6 => Direction8.North,
            7 => Direction8.NorthEast,
            _ => fallback
        };
    }

    /// <summary>
    /// Returns a normalized 2D unit vector representing the specified <see cref="Direction8"/>.
    /// </summary>
    /// <param name="direction">The direction enum value.</param>
    /// <returns>A normalized unit vector.</returns>
    public static Vector2 ToVector(this Direction8 direction) =>
        direction switch
        {
            Direction8.South => new Vector2(0f, 1f),
            Direction8.SouthEast => new Vector2(InvSqrt2, InvSqrt2),
            Direction8.East => new Vector2(1f, 0f),
            Direction8.NorthEast => new Vector2(InvSqrt2, -InvSqrt2),
            Direction8.North => new Vector2(0f, -1f),
            Direction8.NorthWest => new Vector2(-InvSqrt2, -InvSqrt2),
            Direction8.West => new Vector2(-1f, 0f),
            Direction8.SouthWest => new Vector2(-InvSqrt2, InvSqrt2),
            _ => new Vector2(0f, 1f)
        };
}
