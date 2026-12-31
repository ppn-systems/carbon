// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Data;

namespace Carbon.Maps.Landmarks.Places;

/// <summary>What a board says of one thing it points to (ADR-212 D5).</summary>
/// <param name="Found">Whether there is one within reach of the board.</param>
/// <param name="TileX">Its tile X.</param>
/// <param name="TileY">Its tile Y.</param>
/// <param name="Village">The kind of village; none for anything else.</param>
public readonly record struct Waymark(bool Found, int TileX, int TileY, PointOfInterestKind Village)
{
    /// <summary>Distances are told to the nearest so many tiles.</summary>
    public const int DistanceStep = 50;

    // tan(22.5 degrees): half of an eighth of the compass.
    private const double TangentOfSixteenth = 0.41421356237309503;

    /// <summary>Gets the eighth of the compass it lies in from a tile: 0 north, then clockwise to 7, north-west.</summary>
    public int Bearing(int fromX, int fromY)
    {
        // North is up the screen, towards smaller tile rows. Told apart by the slopes of the eighths alone, so that every
        // machine says the same; no two whole tiles lie exactly on a border between two of them.
        double east = this.TileX - (double)fromX;
        double north = fromY - (double)this.TileY;
        if (Math.Abs(east) <= Math.Abs(north) * TangentOfSixteenth)
        {
            return north >= 0d ? 0 : 4;
        }

        if (Math.Abs(north) <= Math.Abs(east) * TangentOfSixteenth)
        {
            return east > 0d ? 2 : 6;
        }

        return east > 0d ? north > 0d ? 1 : 3 : north > 0d ? 7 : 5;
    }

    /// <summary>Gets its distance from a tile, rounded to <see cref="DistanceStep"/> and never less than one step.</summary>
    public int Tiles(int fromX, int fromY)
    {
        double x = this.TileX - (double)fromX;
        double y = this.TileY - (double)fromY;
        int steps = (int)Math.Round(Math.Sqrt((x * x) + (y * y)) / DistanceStep, MidpointRounding.AwayFromZero);
        return Math.Max(1, steps) * DistanceStep;
    }
}
