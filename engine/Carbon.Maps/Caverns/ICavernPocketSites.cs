// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Caverns;

/// <summary>
/// Exposes deterministic <c>GrandHall</c> boss lair and <c>CryptChest</c> coordinates per cavern pocket cell
/// (ADR-077).
/// </summary>
public interface ICavernPocketSites
{
    /// <summary>Gets the width and height of one cavern pocket cell in world tiles.</summary>
    int PocketStride { get; }

    /// <summary>
    /// Gets the guaranteed-walkable boss lair tile and guarded chest tile for the cavern pocket in
    /// (<paramref name="cellX"/>, <paramref name="cellY"/>), if that cell has a <c>GrandHall</c>.
    /// </summary>
    bool TryGetPocketGrandHall(
        int cellX,
        int cellY,
        out (int TileX, int TileY) bossTile,
        out (int TileX, int TileY) chestTile);
}
