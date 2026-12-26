// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Rendering.World.Weathering;

/// <summary>
/// The water of one puddle, row by row of art cells: two overlapping ovals with an uneven edge. Every cell has its own
/// depth, so a puddle fills from its deepest cell outward and dries back the same way.
/// </summary>
internal sealed class PuddleShape
{
    /// <summary>The most rows a puddle has.</summary>
    public const int MostRows = 28;

    private const float Uneven = 0.16f;
    private const float Dry = 0.1f;

    // Start and end column of the water of each row; an empty row ends where it starts.
    private readonly short[] _runs = new short[MostRows * 2];

    /// <summary>Gets the rows of the puddle built last.</summary>
    public int Rows { get; private set; }

    /// <summary>Gets the water of <paramref name="row"/> from one column to before another; both zero where none lies.</summary>
    public (int From, int To) Run(int row) => (uint)row < (uint)this.Rows ? (_runs[row * 2], _runs[(row * 2) + 1]) : (0, 0);

    /// <summary>Gets whether water lies in the cell.</summary>
    public bool Holds(int column, int row)
    {
        (int from, int to) = this.Run(row);
        return column >= from && column < to;
    }

    /// <summary>Lays the water of <paramref name="spot"/> at <paramref name="level"/> (0..1) of the puddles.</summary>
    public void Fill(in PuddleSpot spot, float level)
    {
        this.Rows = Math.Min(spot.Rows, MostRows);
        float fill = level <= Dry ? 0f : MathF.Sqrt((level - Dry) / (1f - Dry));
        float shallowest = 1f - fill;
        Array.Clear(_runs);
        for (int row = 0; row < this.Rows && fill > 0f; row++)
        {
            // From the first wet cell to the last: a deeper level only ever widens it, so drying never adds a cell.
            int from = -1;
            int to = 0;
            for (int column = 0; column < spot.Columns; column++)
            {
                if (Depth(in spot, column, row) > shallowest)
                {
                    from = from < 0 ? column : from;
                    to = column + 1;
                }
            }

            if (from >= 0)
            {
                _runs[row * 2] = (short)from;
                _runs[(row * 2) + 1] = (short)to;
            }
        }
    }

    // Deepest in the middle of the two ovals, nothing at their rim and below nothing outside them.
    private static float Depth(in PuddleSpot spot, int column, int row)
    {
        float x = ((column + 0.5f) / spot.Columns) - 0.5f;
        float y = ((row + 0.5f) / spot.Rows) - 0.5f;
        float left = 1f - (Square((x + 0.16f) / 0.34f) + Square((y + 0.05f) / 0.47f));
        float right = 1f - (Square((x - 0.15f) / 0.36f) + Square((y - 0.09f) / 0.41f));
        float edge = (WeatherHash.Share(column / 4, row / 3, spot.Seed) - 0.5f) * 2f * Uneven;
        return MathF.Max(left, right) + edge;
    }

    private static float Square(float value) => value * value;
}
