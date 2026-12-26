// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Abstractions.Persistence;
using Carbon.Contracts.Maps;

namespace Carbon.Application.World.FastTravel;

/// <summary>Where a waystone or home leads a player now, and the ground they are put down on (ADR-126 D7, ADR-187 D8).</summary>
internal sealed class JourneyGoals(
    IReadOnlyList<TravelPlaces> places,
    IReadOnlyDictionary<string, AuthoritativeWorld> worlds,
    Func<AuthoritativeWorld> town)
{
    /// <summary>Finds the listed destination of <paramref name="id"/>; the list the client chose from may be old.</summary>
    public bool TryFindListed(
        AuthoritativeWorld source, ulong connectionId, ulong ownerId, ulong id, out WaystoneDestination found)
    {
        AuthoritativeWorld hub = town();
        List<WaystoneDestination> destinations = [];
        CharacterHome home = source.Features.TravelPlaces.HomeOf(connectionId);
        WaystoneTravelService.CollectDestinations(places, ownerId, in home, hub.WorldId, hub.SpawnTile, destinations);
        for (int i = 0; i < destinations.Count; i++)
        {
            WaystoneDestination destination = destinations[i];
            if (WaystoneTravelService.IdOf(places, in destination) == id && worlds.ContainsKey(destination.WorldId))
            {
                found = destination;
                return true;
            }
        }

        found = default;
        return false;
    }

    /// <summary>Finds where home is for the connection's player.</summary>
    public bool TryFindHome(AuthoritativeWorld source, ulong connectionId, ulong ownerId, out WaystoneDestination found)
    {
        AuthoritativeWorld hub = town();
        CharacterHome home = source.Features.TravelPlaces.HomeOf(connectionId);
        return WaystoneTravelService.TryResolveHomeRecall(places, ownerId, in home, hub.WorldId, hub.SpawnTile, out found) &&
            worlds.ContainsKey(found.WorldId);
    }

    /// <summary>
    /// Says in which world and where the traveller is put down. ADR-139: the free tile beside the bed or waystone; in
    /// the town, and with none free, beside the balloon dock.
    /// </summary>
    public (string WorldId, Vector2 Position) Ground(in WaystoneDestination destination)
    {
        AuthoritativeWorld target = worlds[destination.WorldId];
        if (destination.Kind != WaystoneDestinationKind.Skyhaven &&
            target.Features.TravelPlaces.TryFindArrivalBeside(destination.TileX, destination.TileY, out Vector2 position))
        {
            return (target.WorldId, position);
        }

        AuthoritativeWorld hub = town();
        return (hub.WorldId, hub.Features.BalloonArrivals.AtDock());
    }
}
