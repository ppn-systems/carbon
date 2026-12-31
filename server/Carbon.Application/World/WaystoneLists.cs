// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.World.Travel;
using Carbon.Application.World.FastTravel;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.Building;

namespace Carbon.Application.World;

/// <summary>Builds what one waystone lists for the traveller standing at it (ADR-126 D6).</summary>
internal static class WaystoneLists
{
    public static WaystoneListOutcome Build<TEndpoint>(
        AuthoritativeWorld source,
        IReadOnlyList<TEndpoint> worlds,
        AuthoritativeWorld hub,
        ulong connectionId,
        int tileX,
        int tileY)
        where TEndpoint : IWaystoneWorldEndpoint
    {
        if (!source.Features.StationAccess.TryValidateStructureAccess(connectionId, tileX, tileY, StructureKind.Waystone, out ulong ownerId))
        {
            return WaystoneListOutcome.Failed(ownerId == 0UL ? OpStatus.NotFound : OpStatus.OutOfRange);
        }

        CharacterHome home = source.Features.TravelPlaces.HomeOf(connectionId);
        List<WaystoneDestination> destinations = [];
        WaystoneTravelService.CollectDestinations(worlds, ownerId, in home, hub.WorldId, hub.SpawnTile, destinations);
        WaystoneEntry[] entries = new WaystoneEntry[destinations.Count];
        for (int i = 0; i < entries.Length; i++)
        {
            WaystoneDestination destination = destinations[i];
            TEndpoint? world = default;
            for (int w = 0; w < worlds.Count; w++)
            {
                if (string.Equals(worlds[w].Id, destination.WorldId, System.StringComparison.OrdinalIgnoreCase))
                {
                    world = worlds[w];
                }
            }

            entries[i] = new WaystoneEntry(
                WaystoneTravelService.IdOf(worlds, in destination),
                world?.WaystoneNameAt(destination.TileX, destination.TileY) ?? string.Empty,
                destination.Kind,
                destination.WorldId,
                destination.TileX,
                destination.TileY,
                world?.BiomeAt(destination.TileX, destination.TileY) ?? 0);
        }

        return new WaystoneListOutcome(OpStatus.Ok, entries);
    }
}
