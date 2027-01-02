// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Underworld;

/// <summary>A world in which a shaft, or the ascent above it, stands at a tile of a cell (ADR-227 D2).</summary>
internal interface IDeepShaftSites
{
    /// <summary>Gets the world tile of the shaft of the mine of a cell.</summary>
    /// <returns><see langword="false"/> for a cell without a mine.</returns>
    bool TryGetDeepShaft(int cellX, int cellY, out (int TileX, int TileY) tile);
}
