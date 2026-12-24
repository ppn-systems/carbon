// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Maps;

namespace Carbon.Application.World.FastTravel;

/// <summary>
/// Resolves home recall scroll destinations and the destinations of a waystone across worlds.
/// </summary>
public static class WaystoneTravelService
{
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
                destination = new WaystoneDestination(world.Id, bedX, bedY, WaystoneDestinationKind.HomeBed);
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
                WaystoneDestinationKind.Skyhaven);
            return true;
        }

        destination = default;
        return false;
    }

    /// <summary>
    /// Fills <paramref name="destinations"/> with everywhere <paramref name="ownerId"/> can travel to from a waystone
    /// (ADR-126 D6): at most <see cref="WaystoneLimits.MaxListedWaystones"/> of their waystones, their home bed and the
    /// Skyhaven plaza.
    /// </summary>
    public static void CollectDestinations<TEndpoint>(
        IReadOnlyList<TEndpoint> worlds,
        ulong ownerId,
        string skyhavenWorldId,
        (int TileX, int TileY) skyhavenSpawnTile,
        List<WaystoneDestination> destinations)
        where TEndpoint : IWaystoneWorldEndpoint
    {
        ArgumentNullException.ThrowIfNull(worlds);
        ArgumentNullException.ThrowIfNull(destinations);

        destinations.Clear();
        CollectSortedOwnedWaystones(worlds, ownerId, destinations);
        if (destinations.Count > WaystoneLimits.MaxListedWaystones)
        {
            destinations.RemoveRange(WaystoneLimits.MaxListedWaystones, destinations.Count - WaystoneLimits.MaxListedWaystones);
        }

        for (int i = 0; i < worlds.Count; i++)
        {
            TEndpoint world = worlds[i];
            if (world.TryFindOwnedBed(ownerId, out int bedX, out int bedY))
            {
                destinations.Add(new WaystoneDestination(world.Id, bedX, bedY, WaystoneDestinationKind.HomeBed));
                break;
            }
        }

        if (!string.IsNullOrEmpty(skyhavenWorldId))
        {
            destinations.Add(new WaystoneDestination(
                skyhavenWorldId,
                skyhavenSpawnTile.TileX,
                skyhavenSpawnTile.TileY,
                WaystoneDestinationKind.Skyhaven));
        }
    }

    /// <summary>
    /// Gets the id the client picks a destination by. It names the kind, the world and the tile, so a destination that
    /// was demolished or changed owner no longer matches any listed one.
    /// </summary>
    public static ulong IdOf<TEndpoint>(IReadOnlyList<TEndpoint> worlds, in WaystoneDestination destination)
        where TEndpoint : IWaystoneWorldEndpoint
    {
        ArgumentNullException.ThrowIfNull(worlds);

        int world = 0;
        for (int i = 0; i < worlds.Count; i++)
        {
            if (string.Equals(worlds[i].Id, destination.WorldId, StringComparison.OrdinalIgnoreCase))
            {
                world = i;
                break;
            }
        }

        const ulong TileMask = (1UL << 26) - 1UL;
        return ((ulong)destination.Kind << 60) |
            ((ulong)(byte)world << 52) |
            (((uint)destination.TileX & TileMask) << 26) |
            ((uint)destination.TileY & TileMask);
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
                destinations.Add(new WaystoneDestination(world.Id, tx, ty, WaystoneDestinationKind.Waystone));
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
