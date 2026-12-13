// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Application.World.FastTravel;

/// <summary>
/// Resolves home recall scroll destinations and waystone-to-waystone fast-travel cycling across worlds.
/// </summary>
public static class WaystoneTravelService
{
    private const int WaystoneProximityTiles = 3;

    /// <summary>
    /// Resolves the home recall destination for <paramref name="ownerId"/>, preferring an owned
    /// <c>WoodBed</c>, then an owned <c>Waystone</c>, and finally the Skyhaven plaza.
    /// </summary>
    public static bool TryResolveHomeRecall<TEndpoint>(
        IReadOnlyList<TEndpoint> worlds,
        ulong ownerId,
        string skyhavenWorldId,
        (int TileX, int TileY) skyhavenSpawnTile,
        out WaystoneDestination destination)
        where TEndpoint : IWaystoneWorldEndpoint
    {
        ArgumentNullException.ThrowIfNull(worlds);

        for (int i = 0; i < worlds.Count; i++)
        {
            TEndpoint world = worlds[i];
            if (world.TryFindOwnedBed(ownerId, out int bedX, out int bedY))
            {
                destination = new WaystoneDestination(world.Id, bedX, bedY, WaystoneTargetKind.HomeBed);
                return true;
            }
        }

        List<WaystoneDestination> waystones = [];
        CollectSortedOwnedWaystones(worlds, ownerId, waystones);
        if (waystones.Count > 0)
        {
            destination = waystones[0];
            return true;
        }

        if (!string.IsNullOrEmpty(skyhavenWorldId))
        {
            destination = new WaystoneDestination(
                skyhavenWorldId,
                skyhavenSpawnTile.TileX,
                skyhavenSpawnTile.TileY,
                WaystoneTargetKind.SkyhavenPlaza);
            return true;
        }

        destination = default;
        return false;
    }

    /// <summary>
    /// Builds the ordered fast-travel cycle <c>[Owned Waystones sorted] -&gt; [Owned Home WoodBed] -&gt; [SkyhavenPlaza]</c>
    /// and advances to the next destination after the entry within 3 tiles of
    /// <c>(currentWorldId, currentTileX, currentTileY)</c>.
    /// </summary>
    public static bool TryResolveNextWaystoneCycle<TEndpoint>(
        IReadOnlyList<TEndpoint> worlds,
        ulong ownerId,
        string currentWorldId,
        int currentTileX,
        int currentTileY,
        string skyhavenWorldId,
        (int TileX, int TileY) skyhavenSpawnTile,
        out WaystoneDestination destination)
        where TEndpoint : IWaystoneWorldEndpoint
    {
        ArgumentNullException.ThrowIfNull(worlds);

        List<WaystoneDestination> cycle = [];
        CollectSortedOwnedWaystones(worlds, ownerId, cycle);

        for (int i = 0; i < worlds.Count; i++)
        {
            TEndpoint world = worlds[i];
            if (world.TryFindOwnedBed(ownerId, out int bedX, out int bedY))
            {
                cycle.Add(new WaystoneDestination(world.Id, bedX, bedY, WaystoneTargetKind.HomeBed));
                break;
            }
        }

        if (!string.IsNullOrEmpty(skyhavenWorldId))
        {
            cycle.Add(new WaystoneDestination(
                skyhavenWorldId,
                skyhavenSpawnTile.TileX,
                skyhavenSpawnTile.TileY,
                WaystoneTargetKind.SkyhavenPlaza));
        }

        if (cycle.Count == 0)
        {
            destination = default;
            return false;
        }

        int currentIndex = -1;
        for (int i = 0; i < cycle.Count; i++)
        {
            WaystoneDestination candidate = cycle[i];
            if (string.Equals(candidate.WorldId, currentWorldId, StringComparison.OrdinalIgnoreCase) &&
                Math.Abs(candidate.TileX - currentTileX) <= WaystoneProximityTiles &&
                Math.Abs(candidate.TileY - currentTileY) <= WaystoneProximityTiles)
            {
                currentIndex = i;
                break;
            }
        }

        int nextIndex = currentIndex >= 0 ? (currentIndex + 1) % cycle.Count : 0;
        destination = cycle[nextIndex];
        return true;
    }

    private static void CollectSortedOwnedWaystones<TEndpoint>(
        IReadOnlyList<TEndpoint> worlds,
        ulong ownerId,
        List<WaystoneDestination> destinations)
        where TEndpoint : IWaystoneWorldEndpoint
    {
        List<(int TileX, int TileY)> perWorld = [];
        int startIndex = destinations.Count;

        for (int i = 0; i < worlds.Count; i++)
        {
            TEndpoint world = worlds[i];
            perWorld.Clear();
            world.CollectWaystones(ownerId, perWorld);
            for (int j = 0; j < perWorld.Count; j++)
            {
                (int tx, int ty) = perWorld[j];
                destinations.Add(new WaystoneDestination(world.Id, tx, ty, WaystoneTargetKind.PlayerWaystone));
            }
        }

        if (destinations.Count - startIndex > 1)
        {
            destinations.Sort(startIndex, destinations.Count - startIndex, WaystoneDestinationComparer.Instance);
        }
    }

    private sealed class WaystoneDestinationComparer : IComparer<WaystoneDestination>
    {
        public static readonly WaystoneDestinationComparer Instance = new();

        public int Compare(WaystoneDestination x, WaystoneDestination y)
        {
            int worldCmp = StringComparer.OrdinalIgnoreCase.Compare(x.WorldId, y.WorldId);
            if (worldCmp != 0)
            {
                return worldCmp;
            }

            int xCmp = x.TileX.CompareTo(y.TileX);
            return xCmp != 0 ? xCmp : x.TileY.CompareTo(y.TileY);
        }
    }
}
