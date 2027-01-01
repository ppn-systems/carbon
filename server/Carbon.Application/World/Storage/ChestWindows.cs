// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.World.Snapshots.Environment;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages.Inventory;
using Carbon.Application.World.SeaPlaces;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Storage;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;

namespace Carbon.Application.World.Storage;

/// <summary>
/// Who has which chest open and what they are sent (ADR-072): the state when the window opens and after every change of the
/// chest or of its pairing. The right is asked again at every push, and a viewer who has lost it is closed. Call under the
/// world lock.
/// </summary>
internal sealed class ChestWindows(
    PlayerRegistry players,
    ChestAccess access,
    ChestHalvesReader halves,
    OutboundTickBuffer outbound,
    SeaChestOpenings seaChests) : IContainerViews
{
    private readonly PlayerRegistry _players = players ?? throw new ArgumentNullException(nameof(players));
    private readonly ChestAccess _access = access ?? throw new ArgumentNullException(nameof(access));
    private readonly ChestHalvesReader _halves = halves ?? throw new ArgumentNullException(nameof(halves));
    private readonly OutboundTickBuffer _outbound = outbound ?? throw new ArgumentNullException(nameof(outbound));
    private readonly Dictionary<ulong, long> _viewers = new(16);
    private readonly List<ulong> _dismissed = new(8);

    /// <summary>Opens or closes a chest window (synchronous form for the tick and tests).</summary>
    /// <param name="connectionId">Requesting player connection.</param>
    /// <param name="tileX">World tile X of the chest.</param>
    /// <param name="tileY">World tile Y of the chest.</param>
    /// <param name="open">Whether to open or close.</param>
    /// <returns>The outcome.</returns>
    public OpStatus Open(ulong connectionId, int tileX, int tileY, bool open)
    {
        if (!open)
        {
            this.Remove(connectionId);
            return OpStatus.Ok;
        }

        OpStatus status = _access.Resolve(connectionId, tileX, tileY, out PlayerState? state, out ChestHalves chest);
        if (status != OpStatus.Ok)
        {
            return status;
        }

        seaChests.OnOpenedLocked(state!, tileX, tileY);

        this.Watch(connectionId, tileX, tileY);
        this.Queue(connectionId, OpStatus.Ok, tileX, tileY, (byte)chest.Pair.Capacity, chest.Primary, chest.Secondary);
        return OpStatus.Ok;
    }

    /// <summary>Sends a player what happens to the chest on the tile from now on.</summary>
    public void Watch(ulong connectionId, int tileX, int tileY) => _viewers[connectionId] = TileKey.Pack(tileX, tileY);

    /// <summary>Stops sending chest updates to a player: a closed window or a player leaving the world.</summary>
    public void Remove(ulong connectionId) => _ = _viewers.Remove(connectionId);

    /// <summary>Gets whether another player, who could use it now, has the chest of the tile open.</summary>
    public bool IsOpenByAnother(ulong connectionId, int tileX, int tileY)
    {
        if (_viewers.Count == 0)
        {
            return false;
        }

        ChestPair pair = _halves.PairOf(tileX, tileY);
        long self = TileKey.Pack(tileX, tileY);
        long first = pair.IsDouble ? TileKey.Pack(pair.PrimaryX, pair.PrimaryY) : self;
        long second = pair.IsDouble ? TileKey.Pack(pair.SecondaryX, pair.SecondaryY) : self;
        foreach (KeyValuePair<ulong, long> viewer in _viewers)
        {
            if (viewer.Key != connectionId && (viewer.Value == self || viewer.Value == first || viewer.Value == second))
            {
                (int openX, int openY) = TileKey.Unpack(viewer.Value);
                if (_access.Resolve(viewer.Key, openX, openY, out _, out _) == OpStatus.Ok)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Tells those watching either half how the chest is now.</summary>
    public void Tell(in ChestPair pair, ChestState? primary, ChestState? secondary)
    {
        long primaryKey = TileKey.Pack(pair.PrimaryX, pair.PrimaryY);
        long secondaryKey = TileKey.Pack(pair.SecondaryX, pair.SecondaryY);
        byte capacity = (byte)pair.Capacity;
        foreach (KeyValuePair<ulong, long> viewer in _viewers)
        {
            if (viewer.Value == primaryKey)
            {
                this.Push(viewer.Key, pair.PrimaryX, pair.PrimaryY, capacity, primary, secondary);
            }
            else if (pair.IsDouble && viewer.Value == secondaryKey)
            {
                this.Push(viewer.Key, pair.SecondaryX, pair.SecondaryY, capacity, primary, secondary);
            }
        }
    }

    /// <summary>Tells those watching the chest on the tile what it holds now.</summary>
    public void Refresh(int tileX, int tileY)
    {
        long key = TileKey.Pack(tileX, tileY);
        if (!this.IsWatched(key) ||
            !_halves.TryGetChest(tileX, tileY, out StructureTile structure) ||
            structure.IsDestroyed ||
            !_halves.TryGetHalves(tileX, tileY, structure.Type, out ChestHalves chest))
        {
            return;
        }

        byte capacity = (byte)chest.Pair.Capacity;
        foreach (KeyValuePair<ulong, long> viewer in _viewers)
        {
            if (viewer.Value == key)
            {
                this.Push(viewer.Key, tileX, tileY, capacity, chest.Primary, chest.Secondary);
            }
        }
    }

    /// <summary>Refreshes the windows on the orthogonal neighbours, whose double-chest pairing may have changed.</summary>
    public void RefreshAdjacent(int tileX, int tileY)
    {
        if (_viewers.Count == 0)
        {
            return;
        }

        this.Refresh(tileX - 1, tileY);
        this.Refresh(tileX + 1, tileY);
        this.Refresh(tileX, tileY - 1);
        this.Refresh(tileX, tileY + 1);
    }

    /// <summary>A wooden chest finished beside another turns a single chest into a double one.</summary>
    public void OnStructureCompletedLocked(int tileX, int tileY, StructureKind kind)
    {
        if (kind == StructureKind.WoodChest)
        {
            this.RefreshAdjacent(tileX, tileY);
        }
    }

    /// <summary>Tells those watching the chest on the tile that it is gone, and closes their windows.</summary>
    public void Dismiss(int tileX, int tileY)
    {
        if (_viewers.Count == 0)
        {
            return;
        }

        long key = TileKey.Pack(tileX, tileY);
        _dismissed.Clear();
        foreach (KeyValuePair<ulong, long> viewer in _viewers)
        {
            if (viewer.Value == key)
            {
                _dismissed.Add(viewer.Key);
            }
        }

        for (int i = 0; i < _dismissed.Count; i++)
        {
            this.Remove(_dismissed[i]);
            this.Queue(_dismissed[i], OpStatus.NotFound, tileX, tileY, ChestState.SlotCount, null, null);
        }
    }

    // Removing the current entry does not disturb the callers' walk over the viewers.
    private void Push(ulong connectionId, int tileX, int tileY, byte capacity, ChestState? primary, ChestState? secondary)
    {
        if (this.HoldsRight(connectionId, tileX, tileY))
        {
            this.Queue(connectionId, OpStatus.Ok, tileX, tileY, capacity, primary, secondary);
            return;
        }

        this.Remove(connectionId);
        this.Queue(connectionId, OpStatus.Forbidden, tileX, tileY, capacity, null, null);
    }

    private bool IsWatched(long key)
    {
        foreach (KeyValuePair<ulong, long> viewer in _viewers)
        {
            if (viewer.Value == key)
            {
                return true;
            }
        }

        return false;
    }

    private bool HoldsRight(ulong connectionId, int tileX, int tileY) =>
        _players.TryGetByConnection(connectionId, out PlayerState? state) && _access.HoldsRight(state, tileX, tileY);

    private void Queue(
        ulong connectionId, OpStatus status, int tileX, int tileY, byte capacity, ChestState? primary, ChestState? secondary)
    {
        ChestState? primarySnapshot = primary is not null && !primary.IsEmpty ? primary.Clone() : null;
        ChestState? secondarySnapshot = secondary is not null && !secondary.IsEmpty ? secondary.Clone() : null;
        ChestStatusSnapshot snapshot = new(status, tileX, tileY, capacity, primarySnapshot, secondarySnapshot);
        _outbound.Pending.ChestStatuses.Add(new OutboundChestStatus(connectionId, snapshot));
    }
}
