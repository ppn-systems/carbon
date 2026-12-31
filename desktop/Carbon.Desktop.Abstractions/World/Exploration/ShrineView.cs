// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Shrines;

namespace Carbon.Desktop.Abstractions.World.Exploration;

/// <summary>The shrines the character used today, as the server last told it (ADR-126).</summary>
/// <param name="Used">The tile of each used shrine.</param>
public readonly record struct ShrineView(ShrineTileWire[]? Used)
{
    /// <summary>Gets whether the shrine on the tile is spent.</summary>
    public bool IsSpent(int tileX, int tileY)
    {
        if (this.Used is not { } used)
        {
            return false;
        }

        foreach (ShrineTileWire tile in used)
        {
            if (tile.TileX == tileX && tile.TileY == tileY)
            {
                return true;
            }
        }

        return false;
    }
}
