// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.Chat;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity;
using Carbon.Contracts.Maps;
using Carbon.Items.Containers;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Carbon.Simulation.World;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.FastTravel;

/// <summary>
/// Fast travel in one world: the owned beds and waystones a traveller may use, the reach checks against them, and the
/// home recalls queued on the tick and started after it.
/// </summary>
internal sealed class FastTravelService : IWaystoneWorldEndpoint
{
    /// <summary>Gets the id of the world whose waystones and beds these are.</summary>
    public required string Id { get; init; }

    private List<PendingRecall> _pendingHomeRecalls = [];
    private List<PendingRecall> _dispatchHomeRecalls = [];
    private Func<ulong, System.Threading.Tasks.Task<WorldTransferOutcome>>? _onHomeRecallRequested;

    private readonly Lock _gate;
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly ChunkWorld2D _chunkWorld;
    private readonly float _tileSize;
    private readonly float _frequency;
    private readonly ChatProfanityMask? _nameMask;
    private readonly Action<int, int> _markChunkDirty;
    private readonly TravelRules _travel;
    private readonly HomeBedRule _homeBeds;
    private readonly ArrivalSpot _arrival;
    private readonly Action<PendingRecall> _returnScrollLocked;
    private readonly OutboundTickBuffer _outbound;
    private readonly ILogger _logger;

    public FastTravelService(
        Lock gate,
        PlayerRegistry players,
        WorldSimulation simulation,
        ChunkWorld2D chunkWorld,
        float tileSize,
        float frequency,
        ChatProfanityMask? nameMask,
        Action<int, int> markChunkDirty,
        TravelRules travel,
        HomeBedRule homeBeds,
        Action<PendingRecall> returnScrollLocked,
        OutboundTickBuffer outbound,
        ILogger logger)
    {
        _frequency = frequency;
        _nameMask = nameMask;
        _markChunkDirty = markChunkDirty;
        _travel = travel;
        _homeBeds = homeBeds;
        _arrival = new ArrivalSpot(chunkWorld, tileSize);
        _returnScrollLocked = returnScrollLocked;
        _outbound = outbound;
        _gate = gate;
        _players = players;
        _simulation = simulation;
        _chunkWorld = chunkWorld;
        _tileSize = tileSize;
        _logger = logger;
    }

    public void SetHomeRecallCallback(Func<ulong, System.Threading.Tasks.Task<WorldTransferOutcome>> callback) =>
        _onHomeRecallRequested = callback ?? throw new ArgumentNullException(nameof(callback));

    /// <inheritdoc cref="IWaystoneWorldEndpoint.IsHomeBed"/>
    public bool IsHomeBed(ulong ownerId, int tileX, int tileY)
    {
        lock (_gate)
        {
            return _homeBeds.TryResolve(ownerId, tileX, tileY, out int anchorX, out int anchorY) && anchorX == tileX && anchorY == tileY;
        }
    }

    /// <summary>Gets where a traveller to the bed or waystone on the tile is put down.</summary>
    public bool TryFindArrivalBeside(int tileX, int tileY, out Vector2 position)
    {
        lock (_gate)
        {
            return _arrival.TryFind(tileX, tileY, out position);
        }
    }

    /// <inheritdoc/>
    public bool TryFindOwnedBed(ulong ownerId, out int tileX, out int tileY)
    {
        lock (_gate)
        {
            return _chunkWorld.Construction.TryFindLowestOwnedAnchor(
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

    /// <summary>Gets the name of the structure on the tile, or an empty string.</summary>
    public string WaystoneNameAt(int tileX, int tileY)
    {
        lock (_gate)
        {
            return _chunkWorld.TryGetDelta(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY), out ChunkDelta? delta) && delta is not null
                ? delta.Contents.StructureNameAt(Chunk2D.ToLocalCoord(tileX), Chunk2D.ToLocalCoord(tileY))
                : string.Empty;
        }
    }

    /// <summary>Gets the generated biome of the tile.</summary>
    public byte BiomeAt(int tileX, int tileY) => (byte)_chunkWorld.Generator.SampleTile(tileX, tileY, _frequency).Biome;

    /// <summary>
    /// Names a waystone of the player on the tick (ADR-126 D8): in reach, theirs, and a name the rules allow. An empty
    /// name clears it. Call under the world lock.
    /// </summary>
    public OpStatus RenameLocked(ulong connectionId, int tileX, int tileY, string name)
    {
        if (!_players.TryGetByConnection(connectionId, out PlayerState? state))
        {
            return OpStatus.Forbidden;
        }

        if (!_chunkWorld.Buildings.TryGetStructure(tileX, tileY, out StructureTile structure) ||
            structure.Type != StructureKind.Waystone ||
            structure.IsDestroyed ||
            !_chunkWorld.TryGetDelta(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY), out ChunkDelta? delta) ||
            delta is null)
        {
            return OpStatus.NotFound;
        }

        if (!this.IsNearStructureTileLocked(state, tileX, tileY, StructureKind.Waystone))
        {
            return OpStatus.OutOfRange;
        }

        if (!_chunkWorld.Construction.TryGetRecord(tileX, tileY, out StructureRecord record) ||
            record.OwnerId != StructureOwners.OwnerIdOf(state.SourceCharacter.Id))
        {
            return OpStatus.Forbidden;
        }

        if (!this.IsAllowedName(name))
        {
            return OpStatus.Invalid;
        }

        delta.Contents.SetStructureName(Chunk2D.ToLocalCoord(tileX), Chunk2D.ToLocalCoord(tileY), name);
        _markChunkDirty(tileX, tileY);
        return OpStatus.Ok;
    }

    // ADR-126 D8: the characters of a character name, and none of the masked words of chat.json.
    private bool IsAllowedName(string name)
    {
        if (name.Length > WaystoneLimits.MaxNameLength)
        {
            return false;
        }

        foreach (char c in name)
        {
            if (!CharacterNameRules.IsAllowedChar(c))
            {
                return false;
            }
        }

        return _nameMask is null || string.Equals(_nameMask.Apply(name), name, StringComparison.Ordinal);
    }

    /// <summary>
    /// Gets the structure owner id of the player bound to <paramref name="connectionId"/>.
    /// </summary>
    public bool TryGetOwnerId(ulong connectionId, out ulong ownerId)
    {
        lock (_gate)
        {
            if (_players.TryGetByConnection(connectionId, out PlayerState? state))
            {
                ownerId = StructureOwners.OwnerIdOf(state.SourceCharacter.Id);
                return true;
            }
        }

        ownerId = 0UL;
        return false;
    }

    /// <summary>
    /// Gets the home of the player bound to <paramref name="connectionId"/>; unset for nobody.
    /// </summary>
    public CharacterHome HomeOf(ulong connectionId)
    {
        lock (_gate)
        {
            return _players.TryGetByConnection(connectionId, out PlayerState? state) ? state.Home : default;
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
        out ulong ownerId)
    {
        lock (_gate)
        {
            if (!_players.TryGetByConnection(connectionId, out PlayerState? state))
            {
                ownerId = 0UL;
                return false;
            }

            ownerId = StructureOwners.OwnerIdOf(state.SourceCharacter.Id);
            return this.IsNearStructureTileLocked(state, tileX, tileY, expectedKind);
        }
    }

    private bool IsNearStructureTileLocked(PlayerState state, int tileX, int tileY, StructureKind expectedKind)
    {
        if (!_simulation.Entities.HasTransform(state.Entity) ||
            !InteractionReach.Of(expectedKind).Covers(_simulation.Entities.GetTransform(state.Entity).Position, _tileSize, tileX, tileY))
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

    /// <summary>
    /// Queues a recall by the scroll in the player's hand, asking first what the journey will ask: a false answer leaves
    /// the scroll in the bag and tells why. Call under the world lock.
    /// </summary>
    public bool QueueHomeRecallLocked(PlayerState state)
    {
        // A lone world has no routes, so no destination.
        OpStatus status = _onHomeRecallRequested is null ? OpStatus.NotFound : _travel.Check(state, WorldTransferPurpose.Recall);
        if (status != OpStatus.Ok)
        {
            this.TellRefusedLocked(state.Session.ConnectionId, status);
            return false;
        }

        ItemSlot scroll = state.Inventory.GetSlot(state.Session.SelectedHotbarSlot) with { Quantity = 1 };
        _pendingHomeRecalls.Add(new PendingRecall(state.Session.ConnectionId, state.SourceCharacter.Id, scroll));
        return true;
    }

    /// <summary>Hands the recalls queued this tick to the dispatch side. Call under the world lock.</summary>
    public void SwapLocked()
    {
        (_pendingHomeRecalls, _dispatchHomeRecalls) = (_dispatchHomeRecalls, _pendingHomeRecalls);
        _pendingHomeRecalls.Clear();
    }

    /// <summary>Starts the swapped recalls. Call after the world lock is released.</summary>
    public void Dispatch()
    {
        if (_dispatchHomeRecalls.Count == 0)
        {
            return;
        }

        Func<ulong, System.Threading.Tasks.Task<WorldTransferOutcome>>? handler = _onHomeRecallRequested;
        if (handler is null)
        {
            _dispatchHomeRecalls.Clear();
            return;
        }

        for (int i = 0; i < _dispatchHomeRecalls.Count; i++)
        {
            _ = this.TravelOrReturnScrollAsync(handler, _dispatchHomeRecalls[i]);
        }

        _dispatchHomeRecalls.Clear();
    }

    // The scroll pays for a journey, not for a try.
    private async System.Threading.Tasks.Task TravelOrReturnScrollAsync(
        Func<ulong, System.Threading.Tasks.Task<WorldTransferOutcome>> handler,
        PendingRecall recall)
    {
        OpStatus status = OpStatus.Conflict;
        try
        {
            WorldTransferOutcome outcome = await handler(recall.ConnectionId).ConfigureAwait(false);
            if (outcome.Status == OpStatus.Ok)
            {
                return;
            }

            status = outcome.Status;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Post-tick home recall failed for connection {ConnectionId}.", recall.ConnectionId);
        }

        lock (_gate)
        {
            _returnScrollLocked(recall);
            this.TellRefusedLocked(recall.ConnectionId, status);
        }
    }

    // A recall is a journey, so the client words its refusal as a portal's.
    private void TellRefusedLocked(ulong connectionId, OpStatus status) =>
        _outbound.Pending.ActionRefusals.Add(new OutboundActionRefusal(connectionId, MapOpCode.PortalInteract, status));
}
