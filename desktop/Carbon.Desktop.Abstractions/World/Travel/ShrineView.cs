// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Abstractions.World.Travel;

/// <summary>The shrines the character used on <paramref name="Day"/>, as the server last told it (ADR-126).</summary>
/// <param name="Day">UTC day number of the tiles.</param>
/// <param name="TileXs">Tile X of each used shrine.</param>
/// <param name="TileYs">Tile Y of each used shrine.</param>
public readonly record struct ShrineView(int Day, int[]? TileXs, int[]? TileYs)
{
    private const long SecondsPerDay = 86_400L;

    /// <summary>Gets the UTC day number of a moment, as the server counts it.</summary>
    public static int DayOf(DateTimeOffset now) => (int)(now.ToUnixTimeSeconds() / SecondsPerDay);

    /// <summary>Gets whether the shrine on the tile is spent on the UTC day <paramref name="today"/>.</summary>
    public bool IsSpent(int tileX, int tileY, int today)
    {
        if (today != this.Day || this.TileXs is not { } xs || this.TileYs is not { } ys)
        {
            return false;
        }

        for (int i = 0; i < xs.Length && i < ys.Length; i++)
        {
            if (xs[i] == tileX && ys[i] == tileY)
            {
                return true;
            }
        }

        return false;
    }
}
