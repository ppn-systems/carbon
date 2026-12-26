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

    private const int Runs = 2;
    private const float Uneven = 0.16f;
    private const float Dry = 0.1f;

    // Start and end column of each run of each row; an empty run ends before it starts.
    private readonly short[] _runs = new short[MostRows * Runs * 2];

    /// <summary>Gets the rows of the puddle built last.</summary>
    public int Rows { get; private set; }

    /// <summary>Gets run <paramref name="run"/> (0 or 1) of <paramref name="row"/>; it is empty when nothing lies there.</summary>
    public (int From, int To) Run(int row, int run)
    {
        int at = ((row * Runs) + run) * 2;
        return (uint)row < (uint)this.Rows ? (_runs[at], _runs[at + 1]) : (0, 0);
    }

    /// <summary>Gets whether water lies in the cell.</summary>
    public bool Holds(int column, int row)
    {
        for (int run = 0; run < Runs; run++)
        {
            (int from, int to) = this.Run(row, run);
            if (column >= from && column < to)
            {
                return true;
            }
        }

        return false;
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
            int run = -1;
            int end = 0;
            for (int column = 0; column < spot.Columns; column++)
            {
                if (Depth(in spot, column, row) <= shallowest)
                {
                    continue;
                }

                // A gap of one cell is a ripple of the edge, not a second water.
                if (run < 0 || (column > end + 1 && run < Runs - 1))
                {
                    run++;
                    _runs[((row * Runs) + run) * 2] = (short)column;
                }

                end = column + 1;
                _runs[(((row * Runs) + run) * 2) + 1] = (short)end;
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
        float edge = (WeatherHash.Share(column / 3, row / 2, spot.Seed) - 0.5f) * 2f * Uneven;
        return MathF.Max(left, right) + edge;
    }

    private static float Square(float value) => value * value;
}
