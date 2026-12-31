// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;

namespace Carbon.Desktop.Rendering.World.Weathering.Trails;

/// <summary>
/// The water of one puddle, row by row of art cells: two overlapping ovals and a small third one with an uneven edge,
/// their sizes and places chosen by the puddle's seed, so that no two are alike. Every cell has its own depth, so a
/// puddle fills from its deepest cells outward and dries back the same way.
/// </summary>
internal sealed class PuddleShape
{
    /// <summary>The most rows a puddle has.</summary>
    public const int MostRows = 36;

    /// <summary>The level of the puddles up to which none stands: about thirty seconds of ordinary rain.</summary>
    public const float Dry = 0.19f;

    private const float Uneven = 0.16f;

    // How much shallower the small third oval is, so that it dries first.
    private const float Shallow = 0.6f;

    // One bit a column.
    private readonly ulong[] _rows = new ulong[MostRows];

    /// <summary>Gets the rows of the puddle built last.</summary>
    public int Rows { get; private set; }

    /// <summary>Gets the water of <paramref name="row"/>, one bit a column.</summary>
    public ulong Row(int row) => (uint)row < (uint)this.Rows ? _rows[row] : 0UL;

    /// <summary>Gets whether water lies in the cell.</summary>
    public bool Holds(int column, int row) => (uint)column < 64u && (this.Row(row) & (1UL << column)) != 0;

    /// <summary>
    /// Takes the first run of set columns out of <paramref name="bits"/>, from one column to before another, if any is left.
    /// </summary>
    public static bool TryTakeRun(ref ulong bits, out int from, out int to)
    {
        from = BitOperations.TrailingZeroCount(bits);
        if (bits == 0UL)
        {
            to = from;
            return false;
        }

        to = from + BitOperations.TrailingZeroCount(~(bits >> from));
        bits = to >= 64 ? 0UL : bits & (~0UL << to);
        return true;
    }

    /// <summary>Lays the water of <paramref name="spot"/> at <paramref name="level"/> (0..1) of the puddles.</summary>
    public void Fill(in PuddleSpot spot, float level)
    {
        this.Rows = Math.Min(spot.Rows, MostRows);
        float shallowest = 1f - (level <= Dry ? 0f : MathF.Sqrt((level - Dry) / (1f - Dry)));
        Array.Clear(_rows);
        if (level <= Dry)
        {
            return;
        }

        Oval first = Main(spot.Seed);
        Oval second = Other(spot.Seed);
        Oval third = Small(spot.Seed);
        for (int row = 0; row < this.Rows; row++)
        {
            float y = ((row + 0.5f) / spot.Rows) - 0.5f;
            for (int column = 0; column < Math.Min(spot.Columns, 64); column++)
            {
                // Two columns at a time: rows are then often alike, which is one quad for the painter.
                float x = (((column | 1) + 0f) / spot.Columns) - 0.5f;
                float edge = (WeatherHash.Share(column / 6, row / 4, spot.Seed) - 0.5f) * 2f * Uneven;
                float depth = MathF.Max(
                    MathF.Max(first.Depth(x, y), second.Depth(x, y)), third.Depth(x, y) * Shallow);
                if (depth + edge > shallowest)
                {
                    _rows[row] |= 1UL << column;
                }
            }
        }
    }

    // Which side the second oval lies to.
    private static float Side(uint seed) => (seed & 1u) == 0u ? 1f : -1f;

    private static float Pick(uint seed, uint salt, float from, float to) =>
        float.Lerp(from, to, WeatherHash.Share((int)seed, 0, salt));

    private static Oval Main(uint seed) => new(
        -Side(seed) * Pick(seed, 41u, 0.06f, 0.18f), Pick(seed, 42u, -0.12f, 0.04f),
        Pick(seed, 43u, 0.28f, 0.36f), Pick(seed, 44u, 0.34f, 0.46f));

    private static Oval Other(uint seed) => new(
        Side(seed) * Pick(seed, 45u, 0.08f, 0.24f), Pick(seed, 46u, -0.16f, 0.2f),
        Pick(seed, 47u, 0.18f, 0.32f), Pick(seed, 48u, 0.22f, 0.4f));

    private static Oval Small(uint seed) => new(
        Side(seed >> 1) * Pick(seed, 49u, 0.3f, 0.41f), Side(seed >> 2) * Pick(seed, 50u, 0.24f, 0.36f),
        Pick(seed, 51u, 0.07f, 0.12f), Pick(seed, 52u, 0.12f, 0.19f));

    // An oval in the box of a puddle, from -0.5 to 0.5 both ways.
    private readonly record struct Oval(float X, float Y, float Wide, float High)
    {
        // Deepest in the middle, nothing at the rim and below nothing outside it.
        public float Depth(float x, float y)
        {
            float across = (x - this.X) / this.Wide;
            float down = (y - this.Y) / this.High;
            return 1f - ((across * across) + (down * down));
        }
    }
}
