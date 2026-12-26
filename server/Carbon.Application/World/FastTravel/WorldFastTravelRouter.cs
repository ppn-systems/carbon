// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Threading.Tasks;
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
    private readonly TravelPlaces[] _places;
    private readonly IReadOnlyDictionary<string, AuthoritativeWorld> _worlds;
    private readonly IWorldJourneys _journeys;
    private readonly JourneyGoals _goals;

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
        _places = new TravelPlaces[worldList.Count];
        for (int i = 0; i < _places.Length; i++)
        {
            _places[i] = worldList[i].Features.TravelPlaces;
        }
        _worlds = worlds ?? throw new ArgumentNullException(nameof(worlds));
        _journeys = journeys ?? throw new ArgumentNullException(nameof(journeys));
        _goals = new JourneyGoals(_places, _worlds, _getDefaultWorld);
    }

    /// <inheritdoc/>
    public ValueTask<WorldTransferOutcome> SubmitPortalInteractAsync(ulong connectionId, string targetWorldId, int portalTileX, int portalTileY)
    {
        ArgumentNullException.ThrowIfNull(targetWorldId);
        if (targetWorldId.StartsWith(WorldPortalTargets.WaystoneTravelPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return ValueTask.FromResult(this.BeginWaystone(connectionId, targetWorldId, portalTileX, portalTileY));
        }

        if (string.Equals(targetWorldId, WorldPortalTargets.WaystoneHome, StringComparison.OrdinalIgnoreCase))
        {
            return ValueTask.FromResult(this.BeginWaystoneHome(connectionId, portalTileX, portalTileY));
        }

        return this.IsBalloonRide(connectionId, targetWorldId)
            ? ValueTask.FromResult(this.BeginBalloon(connectionId, targetWorldId, portalTileX, portalTileY))
            : _journeys.TravelAsync(
                new WorldJourney(connectionId, targetWorldId, WorldTransferPurpose.Portal) { PortalTile = (portalTileX, portalTileY) });
    }

    /// <summary>Makes a journey whose preparation ended. Everything is found again: the world moved on meanwhile.</summary>
    public Task<WorldTransferOutcome> DepartAsync(Departure departure)
    {
        ulong connectionId = departure.ConnectionId;
        JourneyPlan plan = departure.Plan;
        if (plan.Kind == JourneyKind.Balloon)
        {
            return _journeys.TravelAsync(new WorldJourney(connectionId, plan.Target, WorldTransferPurpose.Balloon)
            {
                PortalTile = plan.Station,
                Landmark = plan.Station,
            }).AsTask();
        }

        AuthoritativeWorld source = _resolveForConnection(connectionId);
        if (!source.Features.StationAccess.TryGetOwnerId(connectionId, out ulong ownerId))
        {
            return Task.FromResult(WorldTransferOutcome.Failed(OpStatus.NotFound));
        }

        bool found = plan.Goal == JourneyGoal.Home
            ? _goals.TryFindHome(source, connectionId, ownerId, out WaystoneDestination destination)
            : _goals.TryFindListed(source, connectionId, ownerId, plan.GoalId, out destination);
        if (!found)
        {
            return Task.FromResult(WorldTransferOutcome.Failed(OpStatus.NotFound));
        }

        (string worldId, Vector2 position) = _goals.Ground(in destination);
        WorldTransferPurpose purpose = plan.Kind == JourneyKind.Recall ? WorldTransferPurpose.Recall : WorldTransferPurpose.Waystone;
        return _journeys.TravelAsync(new WorldJourney(connectionId, worldId, purpose)
        {
            Destination = position,
            Landmark = plan.Station,
            Wearies = true,
        }).AsTask();
    }

    // A balloon flies between the town and the overworld; every other exit is taken at once.
    private bool IsBalloonRide(ulong connectionId, string targetWorldId)
    {
        if (!_worlds.TryGetValue(targetWorldId.Trim(), out AuthoritativeWorld? target))
        {
            return false;
        }

        WorldKind source = _resolveForConnection(connectionId).WorldKind;
        return (source == WorldKind.TownHub && target.WorldKind == WorldKind.Overworld) ||
            (source == WorldKind.Overworld && target.WorldKind == WorldKind.TownHub);
    }

    private WorldTransferOutcome BeginBalloon(ulong connectionId, string targetWorldId, int tileX, int tileY)
    {
        OpStatus allowed = _journeys.CheckBalloon(connectionId, targetWorldId, tileX, tileY);
        if (allowed != OpStatus.Ok)
        {
            return WorldTransferOutcome.Failed(allowed);
        }

        AuthoritativeWorld target = _worlds[targetWorldId.Trim()];
        JourneyGoal goal = target.WorldKind == WorldKind.TownHub ? JourneyGoal.Skyhaven : JourneyGoal.Overworld;
        JourneyPlan plan = new(JourneyKind.Balloon, goal, 0UL, target.WorldId, (tileX, tileY));
        return this.Prepare(connectionId, in plan);
    }

    // A journey asked for by packet starts at a waystone the player stands at; only the recall scroll works from anywhere.
    private WorldTransferOutcome BeginWaystoneHome(ulong connectionId, int tileX, int tileY)
    {
        AuthoritativeWorld source = _resolveForConnection(connectionId);
        if (!source.Features.StationAccess.TryValidateStructureAccess(connectionId, tileX, tileY, StructureKind.Waystone, out ulong ownerId))
        {
            return WorldTransferOutcome.Failed(ownerId == 0UL ? OpStatus.NotFound : OpStatus.OutOfRange);
        }

        if (!_goals.TryFindHome(source, connectionId, ownerId, out _))
        {
            return WorldTransferOutcome.Failed(OpStatus.NotFound);
        }

        JourneyPlan plan = new(JourneyKind.Waystone, JourneyGoal.Home, 0UL, string.Empty, (tileX, tileY));
        return this.Prepare(connectionId, in plan);
    }

    // ADR-126 D7: everything is checked again here; the list the client chose from may be old.
    private WorldTransferOutcome BeginWaystone(ulong connectionId, string targetWorldId, int tileX, int tileY)
    {
        if (!ulong.TryParse(
            targetWorldId.AsSpan(WorldPortalTargets.WaystoneTravelPrefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out ulong id))
        {
            return WorldTransferOutcome.Failed(OpStatus.Invalid);
        }

        AuthoritativeWorld source = _resolveForConnection(connectionId);
        if (!source.Features.StationAccess.TryValidateStructureAccess(connectionId, tileX, tileY, StructureKind.Waystone, out ulong ownerId))
        {
            return WorldTransferOutcome.Failed(ownerId == 0UL ? OpStatus.NotFound : OpStatus.OutOfRange);
        }

        if (!_goals.TryFindListed(source, connectionId, ownerId, id, out WaystoneDestination destination))
        {
            return WorldTransferOutcome.Failed(OpStatus.NotFound);
        }

        JourneyGoal goal = destination.Kind switch
        {
            WaystoneDestinationKind.Skyhaven => JourneyGoal.Skyhaven,
            WaystoneDestinationKind.Waystone => JourneyGoal.Waystone,
            WaystoneDestinationKind.HomeBed => JourneyGoal.HomeBed,
            _ => JourneyGoal.HomeBed,
        };
        JourneyPlan plan = new(JourneyKind.Waystone, goal, id, string.Empty, (tileX, tileY));
        return this.Prepare(connectionId, in plan);
    }

    private WorldTransferOutcome Prepare(ulong connectionId, in JourneyPlan plan)
    {
        _resolveForConnection(connectionId).Features.Journeys.Begin(connectionId, in plan);
        return WorldTransferOutcome.Preparing();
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

        return WaystoneLists.Build(source, _places, _getDefaultWorld(), connectionId, tileX, tileY);
    }
}
