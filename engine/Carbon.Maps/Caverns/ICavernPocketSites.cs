// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Caverns.Kinds;

namespace Carbon.Maps.Caverns;

/// <summary>
/// Exposes deterministic <c>GrandHall</c> boss lair and <c>CryptChest</c> coordinates per cavern pocket cell
/// (ADR-077).
/// </summary>
public interface ICavernPocketSites
{
    /// <summary>Gets the width and height of one cavern pocket cell in world tiles.</summary>
    int PocketStride { get; }

    /// <summary>Gets the kind of mine of the pocket in a cell; <see cref="MineKind.Stone"/> where the cell has none.</summary>
    MineKind MineOf(int cellX, int cellY);

    /// <summary>
    /// Gets the guaranteed-walkable boss lair tile and guarded chest tile for the cavern pocket in
    /// (<paramref name="cellX"/>, <paramref name="cellY"/>), if that cell has a <c>GrandHall</c>.
    /// </summary>
    bool TryGetPocketGrandHall(
        int cellX,
        int cellY,
        out (int TileX, int TileY) bossTile,
        out (int TileX, int TileY) chestTile);

    /// <summary>Gets the tiles of the miner's caches of the pocket in a cell (ADR-194 D5).</summary>
    System.ReadOnlySpan<(int TileX, int TileY)> MinerCachesOf(int cellX, int cellY);
}
