// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps;
using Carbon.Maps.Building.Structures;

namespace Carbon.Application.World.FastTravel;

/// <summary>
/// Routes waystone cycling (<see cref="WorldPortalTargets.WaystoneNext"/>) and home recall
/// (<see cref="WorldPortalTargets.WaystoneHome"/>) across loaded <see cref="AuthoritativeWorld"/> instances.
/// </summary>
internal sealed class WorldFastTravelRouter
{
    private readonly Func<ulong, AuthoritativeWorld> _resolveForConnection;
    private readonly Func<AuthoritativeWorld> _getDefaultWorld;
    private readonly IReadOnlyList<AuthoritativeWorld> _worldList;
    private readonly IReadOnlyDictionary<string, AuthoritativeWorld> _worlds;
    private readonly Func<ulong, string, (int X, int Y)?, Vector2?, bool, CancellationToken, ValueTask<WorldTransferOutcome>> _executeWorldTransferAsync;

    /// <summary>Initializes a new instance of the <see cref="WorldFastTravelRouter"/> class.</summary>
    public WorldFastTravelRouter(
        Func<ulong, AuthoritativeWorld> resolveForConnection,
        Func<AuthoritativeWorld> getDefaultWorld,
        IReadOnlyList<AuthoritativeWorld> worldList,
        IReadOnlyDictionary<string, AuthoritativeWorld> worlds,
        Func<ulong, string, (int X, int Y)?, Vector2?, bool, CancellationToken, ValueTask<WorldTransferOutcome>> executeWorldTransferAsync)
    {
        _resolveForConnection = resolveForConnection ?? throw new ArgumentNullException(nameof(resolveForConnection));
        _getDefaultWorld = getDefaultWorld ?? throw new ArgumentNullException(nameof(getDefaultWorld));
        _worldList = worldList ?? throw new ArgumentNullException(nameof(worldList));
        _worlds = worlds ?? throw new ArgumentNullException(nameof(worlds));
        _executeWorldTransferAsync = executeWorldTransferAsync ?? throw new ArgumentNullException(nameof(executeWorldTransferAsync));
    }

    /// <summary>Attempts to handle a portal interaction targeting a waystone or home recall.</summary>
    public bool TryHandlePortalTarget(
        ulong connectionId,
        string targetWorldId,
        int portalTileX,
        int portalTileY,
        out ValueTask<WorldTransferOutcome> outcomeTask)
    {
        if (string.Equals(targetWorldId, WorldPortalTargets.WaystoneNext, StringComparison.OrdinalIgnoreCase))
        {
            outcomeTask = this.ExecuteWaystoneCycleAsync(connectionId, portalTileX, portalTileY);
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
    public Task ExecuteHomeRecallAsync(ulong connectionId) =>
        this.ExecuteHomeRecallCoreAsync(connectionId, notifyOutbound: true).AsTask();

    // A journey asked for by packet starts at a waystone the player stands at; only the recall scroll works from anywhere.
    private ValueTask<WorldTransferOutcome> ExecuteHomeFromWaystoneAsync(ulong connectionId, int portalTileX, int portalTileY)
    {
        AuthoritativeWorld source = _resolveForConnection(connectionId);
        return source.TryValidateStructureAccess(connectionId, portalTileX, portalTileY, StructureKind.Waystone, out ulong ownerId)
            ? this.ExecuteHomeRecallCoreAsync(connectionId, notifyOutbound: false)
            : ValueTask.FromResult(WorldTransferOutcome.Failed(ownerId == 0UL ? OpStatus.NotFound : OpStatus.OutOfRange));
    }

    private async ValueTask<WorldTransferOutcome> ExecuteWaystoneCycleAsync(ulong connectionId, int portalTileX, int portalTileY)
    {
        AuthoritativeWorld source = _resolveForConnection(connectionId);
        if (!source.TryValidateStructureAccess(connectionId, portalTileX, portalTileY, StructureKind.Waystone, out ulong ownerId))
        {
            return WorldTransferOutcome.Failed(ownerId == 0UL ? OpStatus.NotFound : OpStatus.OutOfRange);
        }

        AuthoritativeWorld hub = _getDefaultWorld();
        if (!WaystoneTravelService.TryResolveNextWaystoneCycle(
            _worldList,
            ownerId,
            source.WorldId,
            portalTileX,
            portalTileY,
            hub.WorldId,
            hub.SpawnTile,
            out WaystoneDestination dest) ||
            !_worlds.TryGetValue(dest.WorldId, out AuthoritativeWorld? destWorld))
        {
            return WorldTransferOutcome.Failed(OpStatus.NotFound);
        }

        Vector2 destPos = new((dest.TileX + 0.5f) * destWorld.TileSize, (dest.TileY + 0.5f) * destWorld.TileSize);
        return await _executeWorldTransferAsync(
            connectionId,
            dest.WorldId,
            null,
            destPos,
            false,
            CancellationToken.None).ConfigureAwait(false);
    }

    private async ValueTask<WorldTransferOutcome> ExecuteHomeRecallCoreAsync(ulong connectionId, bool notifyOutbound)
    {
        AuthoritativeWorld source = _resolveForConnection(connectionId);
        if (!source.TryGetOwnerId(connectionId, out ulong ownerId))
        {
            return WorldTransferOutcome.Failed(OpStatus.NotFound);
        }

        AuthoritativeWorld hub = _getDefaultWorld();
        if (!WaystoneTravelService.TryResolveHomeRecall(
            _worldList,
            ownerId,
            hub.WorldId,
            hub.SpawnTile,
            out WaystoneDestination dest) ||
            !_worlds.TryGetValue(dest.WorldId, out AuthoritativeWorld? destWorld))
        {
            return WorldTransferOutcome.Failed(OpStatus.NotFound);
        }

        Vector2 destPos = new((dest.TileX + 0.5f) * destWorld.TileSize, (dest.TileY + 0.5f) * destWorld.TileSize);
        return await _executeWorldTransferAsync(
            connectionId,
            dest.WorldId,
            null,
            destPos,
            notifyOutbound,
            CancellationToken.None).ConfigureAwait(false);
    }
}
