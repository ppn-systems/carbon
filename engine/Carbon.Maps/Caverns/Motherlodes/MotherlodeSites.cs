// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Primitives.Math;

namespace Carbon.Maps.Caverns.Motherlodes;

/// <summary>Finds the motherlode a tile is the anchor of.</summary>
public static class MotherlodeSites
{
    /// <summary>Gets the motherlode that stands on a world tile.</summary>
    public static bool TryGetAt(ICavernPocketSites sites, int tileX, int tileY, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out MotherlodeSite? site)
    {
        System.ArgumentNullException.ThrowIfNull(sites);
        site = sites.MotherlodeOf(
            DeterministicMath.FloorDiv(tileX, sites.PocketStride), DeterministicMath.FloorDiv(tileY, sites.PocketStride));
        return site is not null && site.TileX == tileX && site.TileY == tileY;
    }
}
