// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.World.Hosting;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps;
using Carbon.Maps.Building.Structures;

namespace Carbon.Application.World.FastTravel;

/// <summary>
/// Routes waystone travel (<see cref="WorldPortalTargets.WaystoneTravelPrefix"/>), its list and rename, and home recall
/// (<see cref="WorldPortalTargets.WaystoneHome"/>) across loaded <see cref="AuthoritativeWorld"/> instances.
/// </summary>
internal sealed class WorldFastTravelRouter : IWorldTravelService
{
    private readonly Func<ulong, AuthoritativeWorld> _resolveForConnection;
    private readonly Func<AuthoritativeWorld> _getDefaultWorld;
    private readonly FastTravelService[] _endpoints;
    private readonly IReadOnlyDictionary<string, AuthoritativeWorld> _worlds;
    private readonly IWorldJourneys _journeys;

    /// <summary>Initializes a new instance of the <see cref="WorldFastTravelRouter"/> class.</summary>
    public WorldFastTravelRouter(
        Func<ulong, AuthoritativeWorld> resolveForConnection,
        Func<AuthoritativeWorld> getDefaultWorld,
        IReadOnlyList<AuthoritativeWorld> worldList,
        IReadOnlyDictionary<string, AuthoritativeWorld> worlds,
        IWorldJourneys journeys)
    {
        _resolveForConnection = resolveForConnection ?? throw new ArgumentNullException(nameof(resolveForConnection));
        _getDefaultWorld = getDefaultWorld ?? throw new ArgumentNullException(nameof(getDefaultWorld));
        ArgumentNullException.ThrowIfNull(worldList);
        _endpoints = new FastTravelService[worldList.Count];
        for (int i = 0; i < _endpoints.Length; i++)
        {
            _endpoints[i] = worldList[i].Features.FastTravel;
        }

        _worlds = worlds ?? throw new ArgumentNullException(nameof(worlds));
        _journeys = journeys ?? throw new ArgumentNullException(nameof(journeys));
    }

    /// <inheritdoc/>
    public ValueTask<WorldTransferOutcome> SubmitPortalInteractAsync(ulong connectionId, string targetWorldId, int portalTileX, int portalTileY)
    {
        ArgumentNullException.ThrowIfNull(targetWorldId);
        return this.TryHandlePortalTarget(connectionId, targetWorldId, portalTileX, portalTileY, out ValueTask<WorldTransferOutcome> fastTravel)
            ? fastTravel
            : _journeys.TravelAsync(
                new WorldJourney(connectionId, targetWorldId, WorldTransferPurpose.Portal) { PortalTile = (portalTileX, portalTileY) });
    }

    // A portal target may name a waystone or home instead of a world.
    private bool TryHandlePortalTarget(
        ulong connectionId,
        string targetWorldId,
        int portalTileX,
        int portalTileY,
        out ValueTask<WorldTransferOutcome> outcomeTask)
    {
        if (targetWorldId.StartsWith(WorldPortalTargets.WaystoneTravelPrefix, StringComparison.OrdinalIgnoreCase))
        {
            outcomeTask = this.ExecuteTravelAsync(
                connectionId, targetWorldId[WorldPortalTargets.WaystoneTravelPrefix.Length..], portalTileX, portalTileY);
            return true;
        }

        if (string.Equals(targetWorldId, WorldPortalTargets.WaystoneHome, StringComparison.OrdinalIgnoreCase))
        {
            outcomeTask = this.ExecuteHomeFromWaystoneAsync(connectionId, portalTileX, portalTileY);
            return true;
        }

        outcomeTask = default;
        return false;
    }

    /// <summary>Executes a post-tick home recall triggered by a consumable scroll.</summary>
    public Task<WorldTransferOutcome> ExecuteHomeRecallAsync(ulong connectionId) =>
        this.ExecuteHomeRecallCoreAsync(connectionId, WorldTransferPurpose.Recall).AsTask();

    // A journey asked for by packet starts at a waystone the player stands at; only the recall scroll works from anywhere.
    private ValueTask<WorldTransferOutcome> ExecuteHomeFromWaystoneAsync(ulong connectionId, int portalTileX, int portalTileY)
    {
        AuthoritativeWorld source = _resolveForConnection(connectionId);
        if (!source.Features.FastTravel.TryValidateStructureAccess(connectionId, portalTileX, portalTileY, StructureKind.Waystone, out ulong ownerId))
        {
            return ValueTask.FromResult(WorldTransferOutcome.Failed(ownerId == 0UL ? OpStatus.NotFound : OpStatus.OutOfRange));
        }

        OpStatus allowed = source.CheckTravel(connectionId, WorldTransferPurpose.Waystone);
        return allowed == OpStatus.Ok
            ? this.ExecuteHomeRecallCoreAsync(connectionId, WorldTransferPurpose.Waystone)
            : ValueTask.FromResult(WorldTransferOutcome.Failed(allowed));
    }

    /// <summary>Renames the waystone used, or only lists its destinations (ADR-126 D6, D8).</summary>
    public async ValueTask<WaystoneListOutcome> SubmitWaystoneCommandAsync(
        ulong connectionId,
        WaystoneCommandKind kind,
        int tileX,
        int tileY,
        string name)
    {
        AuthoritativeWorld source = _resolveForConnection(connectionId);
        if (kind == WaystoneCommandKind.Rename)
        {
            WorldMutationOutcome renamed = await source.Features.WaystoneRequests.SubmitRenameAsync(connectionId, tileX, tileY, name).ConfigureAwait(false);
            if (renamed.Status != OpStatus.Ok)
            {
                return WaystoneListOutcome.Failed(renamed.Status);
            }
        }
        else if (kind != WaystoneCommandKind.List)
        {
            return WaystoneListOutcome.Failed(OpStatus.Invalid);
        }

        return WaystoneLists.Build(source, _endpoints, _getDefaultWorld(), connectionId, tileX, tileY);
    }

    // ADR-126 D7: everything is checked again here; the list the client chose from may be old.
    private async ValueTask<WorldTransferOutcome> ExecuteTravelAsync(ulong connectionId, string destinationId, int portalTileX, int portalTileY)
    {
        if (!ulong.TryParse(destinationId, NumberStyles.None, CultureInfo.InvariantCulture, out ulong id))
        {
            return WorldTransferOutcome.Failed(OpStatus.Invalid);
        }

        AuthoritativeWorld source = _resolveForConnection(connectionId);
        if (!source.Features.FastTravel.TryValidateStructureAccess(connectionId, portalTileX, portalTileY, StructureKind.Waystone, out ulong ownerId))
        {
            return WorldTransferOutcome.Failed(ownerId == 0UL ? OpStatus.NotFound : OpStatus.OutOfRange);
        }

        OpStatus allowed = source.CheckTravel(connectionId, WorldTransferPurpose.Waystone);
        if (allowed != OpStatus.Ok)
        {
            return WorldTransferOutcome.Failed(allowed);
        }

        AuthoritativeWorld hub = _getDefaultWorld();
        List<WaystoneDestination> destinations = [];
        CharacterHome home = source.Features.FastTravel.HomeOf(connectionId);
        WaystoneTravelService.CollectDestinations(_endpoints, ownerId, in home, hub.WorldId, hub.SpawnTile, destinations);
        for (int i = 0; i < destinations.Count; i++)
        {
            WaystoneDestination destination = destinations[i];
            if (WaystoneTravelService.IdOf(_endpoints, in destination) == id &&
                _worlds.ContainsKey(destination.WorldId))
            {
                return await this.ArriveAsync(connectionId, destination, WorldTransferPurpose.Waystone).ConfigureAwait(false);
            }
        }

        return WorldTransferOutcome.Failed(OpStatus.NotFound);
    }

    private async ValueTask<WorldTransferOutcome> ExecuteHomeRecallCoreAsync(ulong connectionId, WorldTransferPurpose purpose)
    {
        AuthoritativeWorld source = _resolveForConnection(connectionId);
        if (!source.Features.FastTravel.TryGetOwnerId(connectionId, out ulong ownerId))
        {
            return WorldTransferOutcome.Failed(OpStatus.NotFound);
        }

        CharacterHome home = source.Features.FastTravel.HomeOf(connectionId);
        AuthoritativeWorld hub = _getDefaultWorld();
        if (!WaystoneTravelService.TryResolveHomeRecall(
            _endpoints,
            ownerId,
            in home,
            hub.WorldId,
            hub.SpawnTile,
            out WaystoneDestination dest) ||
            !_worlds.ContainsKey(dest.WorldId))
        {
            return WorldTransferOutcome.Failed(OpStatus.NotFound);
        }

        return await this.ArriveAsync(connectionId, dest, purpose).ConfigureAwait(false);
    }

    // ADR-139: the world of arrival finds the free tile beside the bed or waystone before the traveller is put down;
    // with none, they arrive on the plaza.
    private ValueTask<WorldTransferOutcome> ArriveAsync(ulong connectionId, WaystoneDestination destination, WorldTransferPurpose purpose)
    {
        AuthoritativeWorld target = _worlds[destination.WorldId];
        if (destination.Kind == WaystoneDestinationKind.Skyhaven ||
            !target.Features.FastTravel.TryFindArrivalBeside(destination.TileX, destination.TileY, out Vector2 position))
        {
            target = _getDefaultWorld();
            position = target.DefaultSpawnWorldPosition;
        }

        return _journeys.TravelAsync(new WorldJourney(connectionId, target.WorldId, purpose) { Destination = position });
    }
}
