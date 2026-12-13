// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Construction;
using Carbon.Application.World.FastTravel;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Maps.Building.Structures;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World;

public sealed partial class AuthoritativeWorld : IWaystoneWorldEndpoint
{
    private List<ulong> _pendingHomeRecalls = [];
    private List<ulong> _dispatchHomeRecalls = [];
    private Func<ulong, System.Threading.Tasks.Task>? _onHomeRecallRequested;

    /// <inheritdoc/>
    string IWaystoneWorldEndpoint.Id => this.WorldId;

    /// <inheritdoc/>
    WorldKind IWaystoneWorldEndpoint.Kind => this.WorldKind;

    /// <summary>Gets the world spawn tile coordinate.</summary>
    public (int TileX, int TileY) SpawnTile => (
        (int)MathF.Floor(_chunkWorld.SpawnWorldPosition.X / this.TileSize),
        (int)MathF.Floor(_chunkWorld.SpawnWorldPosition.Y / this.TileSize));

    internal void SetHomeRecallCallback(Func<ulong, System.Threading.Tasks.Task> callback) =>
        _onHomeRecallRequested = callback ?? throw new ArgumentNullException(nameof(callback));

    /// <inheritdoc/>
    public bool TryFindOwnedBed(ulong ownerId, out int tileX, out int tileY)
    {
        lock (_gate)
        {
            return _chunkWorld.Construction.TryFindFirstOwnedAnchor(
                ownerId,
                _chunkWorld.Buildings,
                StructureKind.WoodBed,
                out tileX,
                out tileY);
        }
    }

    /// <inheritdoc/>
    public void CollectWaystones(ulong ownerId, List<(int TileX, int TileY)> results)
    {
        ArgumentNullException.ThrowIfNull(results);

        lock (_gate)
        {
            _chunkWorld.Construction.CollectOwnedAnchors(
                ownerId,
                _chunkWorld.Buildings,
                StructureKind.Waystone,
                results);
        }
    }

    /// <summary>Gets the structure owner id for the player bound to <paramref name="connectionId"/>.</summary>
    public bool TryGetOwnerId(ulong connectionId, out ulong ownerId)
    {
        lock (_gate)
        {
            if (_players.TryGetByConnection(connectionId, out PlayerState? state))
            {
                ownerId = ConstructionService.OwnerIdOf(state.SourceCharacter.Id);
                return true;
            }
        }

        ownerId = 0UL;
        return false;
    }

    /// <summary>
    /// Verifies that the player bound to <paramref name="connectionId"/> is within reach of an intact
    /// <paramref name="expectedKind"/> at or adjacent to (<paramref name="tileX"/>, <paramref name="tileY"/>).
    /// </summary>
    public bool IsNearStructureTile(ulong connectionId, int tileX, int tileY, StructureKind expectedKind, float maxRadiusTiles = 4.5f)
    {
        lock (_gate)
        {
            return _players.TryGetByConnection(connectionId, out PlayerState? state) &&
                   this.IsNearStructureTileLocked(state, tileX, tileY, expectedKind, maxRadiusTiles);
        }
    }

    /// <summary>
    /// Validates under a single world lock that <paramref name="connectionId"/> is within reach of an intact
    /// <paramref name="expectedKind"/> at or adjacent to (<paramref name="tileX"/>, <paramref name="tileY"/>) and
    /// outputs the player's structure <paramref name="ownerId"/>.
    /// </summary>
    public bool TryValidateStructureAccess(
        ulong connectionId,
        int tileX,
        int tileY,
        StructureKind expectedKind,
        out ulong ownerId,
        float maxRadiusTiles = 4.5f)
    {
        lock (_gate)
        {
            if (!_players.TryGetByConnection(connectionId, out PlayerState? state))
            {
                ownerId = 0UL;
                return false;
            }

            ownerId = ConstructionService.OwnerIdOf(state.SourceCharacter.Id);
            return this.IsNearStructureTileLocked(state, tileX, tileY, expectedKind, maxRadiusTiles);
        }
    }

    private bool IsNearStructureTileLocked(PlayerState state, int tileX, int tileY, StructureKind expectedKind, float maxRadiusTiles)
    {
        if (!_simulation.Entities.HasTransform(state.Entity))
        {
            return false;
        }

        Vector2 pos = _simulation.Entities.GetTransform(state.Entity).Position;
        float cx = (tileX + 0.5f) * this.TileSize;
        float cy = (tileY + 0.5f) * this.TileSize;
        float maxDist = maxRadiusTiles * this.TileSize;
        float dx = pos.X - cx;
        float dy = pos.Y - cy;
        if ((dx * dx) + (dy * dy) > maxDist * maxDist)
        {
            return false;
        }

        for (int oy = -1; oy <= 1; oy++)
        {
            for (int ox = -1; ox <= 1; ox++)
            {
                if (_chunkWorld.Buildings.TryGetStructure(tileX + ox, tileY + oy, out StructureTile st) &&
                    st.IsOccupied &&
                    !st.IsDestroyed &&
                    st.Type == expectedKind)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private bool QueueHomeRecallLocked(PlayerState state)
    {
        if (state.IsDead || _onHomeRecallRequested is null)
        {
            return false;
        }

        _pendingHomeRecalls.Add(state.Session.ConnectionId);
        return true;
    }

    private void DispatchHomeRecalls()
    {
        if (_dispatchHomeRecalls.Count == 0)
        {
            return;
        }

        Func<ulong, System.Threading.Tasks.Task>? handler = _onHomeRecallRequested;
        if (handler is null)
        {
            _dispatchHomeRecalls.Clear();
            return;
        }

        for (int i = 0; i < _dispatchHomeRecalls.Count; i++)
        {
            ulong connectionId = _dispatchHomeRecalls[i];
            _ = this.InvokeHomeRecallSafeAsync(handler, connectionId);
        }

        _dispatchHomeRecalls.Clear();
    }

    private async System.Threading.Tasks.Task InvokeHomeRecallSafeAsync(
        Func<ulong, System.Threading.Tasks.Task> handler,
        ulong connectionId)
    {
        try
        {
            await handler(connectionId).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Post-tick home recall failed for connection {ConnectionId}.", connectionId);
        }
    }
}
