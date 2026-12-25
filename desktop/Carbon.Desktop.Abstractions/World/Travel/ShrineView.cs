// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.World.Travel;

/// <summary>The shrines the character used today, as the server last told it (ADR-126).</summary>
/// <param name="TileXs">Tile X of each used shrine.</param>
/// <param name="TileYs">Tile Y of each used shrine.</param>
public readonly record struct ShrineView(int[]? TileXs, int[]? TileYs)
{
    /// <summary>Gets whether the shrine on the tile is spent.</summary>
    public bool IsSpent(int tileX, int tileY)
    {
        if (this.TileXs is not { } xs || this.TileYs is not { } ys)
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
