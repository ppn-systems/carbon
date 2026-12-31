// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Rendering.Effects.Forge.Outcomes;

/// <summary>
/// The flight of single-cell sparks from a blow: an arc, one bounce on the anvil, and out. A pure function of the time,
/// so a spark needs no state.
/// </summary>
internal static class SparkBurst
{
    public const float LongestLife = 0.55f;

    private const float Gravity = 190f;
    private const float Spring = 0.45f;

    /// <summary>Where spark <paramref name="index"/> is <paramref name="age"/> seconds after its blow.</summary>
    /// <param name="index">Which spark of the burst.</param>
    /// <param name="seed">The blow's seed.</param>
    /// <param name="age">Seconds since the blow.</param>
    /// <param name="speed">Strength of the blow, about 1.</param>
    /// <param name="drop">Cells from the start down to where it bounces.</param>
    /// <param name="column">Cells right of the start.</param>
    /// <param name="row">Cells below the start.</param>
    /// <param name="left">The share of its life still to come.</param>
    public static bool TryLocate(int index, int seed, float age, float speed, float drop, out int column, out int row, out float left)
    {
        column = 0;
        row = 0;
        left = 0f;
        float life = LongestLife * (0.55f + (0.45f * SmithMath.Hash(seed + (index * 3))));
        if (age < 0f || age >= life)
        {
            return false;
        }

        float side = index % 2 == 0 ? -1f : 1f;
        float vx = side * (16f + (46f * SmithMath.Hash(seed + (index * 3) + 1))) * speed;
        float vy = -(14f + (52f * SmithMath.Hash(seed + (index * 3) + 2))) * speed;
        float x = vx * age;
        float y = (vy * age) + (0.5f * Gravity * age * age);
        if (y > drop)
        {
            float fall = (-vy + MathF.Sqrt((vy * vy) + (2f * Gravity * drop))) / Gravity;
            float rest = age - fall;
            float back = -Spring * (vy + (Gravity * fall));
            x = (vx * fall) + (vx * 0.6f * rest);
            y = drop + (back * rest) + (0.5f * Gravity * rest * rest);
            if (y > drop)
            {
                return false;
            }
        }

        column = (int)MathF.Round(x);
        row = (int)MathF.Round(y);
        left = 1f - (age / life);
        return true;
    }
}
