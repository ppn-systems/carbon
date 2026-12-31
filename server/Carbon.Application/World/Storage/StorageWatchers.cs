// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages.Inventory;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items.Storage;
using Carbon.Maps.Data;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Storage;

/// <summary>The totals of the chests in reach, pushed while a crafting or build window is open (ADR-123).</summary>
internal sealed class StorageWatchers : IContainerViews
{
    /// <summary>The most items one totals push lists.</summary>
    public const int MaxStorageEntries = 256;

    private readonly NearbyGoods _goods;
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly float _tileSize;
    private readonly ushort _tickRate;
    private readonly OutboundTickBuffer _outbound;
    private readonly IWorldClock _clock;
    private readonly Dictionary<ulong, StorageWatcher> _watchers = new(8);
    private readonly Dictionary<ushort, long> _totals = new(64);
    private readonly List<(ushort ItemId, int Total)> _sorted = new(64);

    /// <summary>Initializes a new instance of the <see cref="StorageWatchers"/> class.</summary>
    public StorageWatchers(
        NearbyGoods goods,
        PlayerRegistry players,
        WorldSimulation simulation,
        float tileSize,
        ushort tickRate,
        OutboundTickBuffer outbound,
        IWorldClock clock)
    {
        _goods = goods;
        _players = players;
        _simulation = simulation;
        _tileSize = tileSize;
        _tickRate = tickRate;
        _outbound = outbound;
        _clock = clock;
    }

    /// <summary>Forgets a leaving player.</summary>
    public void RemoveLocked(ulong connectionId) => _ = _watchers.Remove(connectionId);

    void IContainerViews.Remove(ulong connectionId) => this.RemoveLocked(connectionId);

    /// <summary>Starts, changes or stops the pushes to a player.</summary>
    public OpStatus WatchLocked(ulong connectionId, StorageWatchPurpose purpose)
    {
        if (!_players.TryGetByConnection(connectionId, out PlayerState? state))
        {
            return OpStatus.Forbidden;
        }

        bool watch = purpose != StorageWatchPurpose.None;
        if (!_watchers.TryGetValue(connectionId, out StorageWatcher? watcher))
        {
            if (!watch)
            {
                return OpStatus.Ok;
            }

            _watchers[connectionId] = watcher = new StorageWatcher();
        }

        watcher.Purpose = purpose;
        if (watch)
        {
            // A window that opens is told even when nothing changed since it was last open.
            watcher.Sent = false;
            this.PushTotalsIfDue(state, watcher);
        }

        return OpStatus.Ok;
    }

    /// <summary>Pushes what is due.</summary>
    public void TickLocked()
    {
        if (_watchers.Count == 0)
        {
            return;
        }

        foreach (KeyValuePair<ulong, StorageWatcher> entry in _watchers)
        {
            if (entry.Value.Purpose != StorageWatchPurpose.None && _players.TryGetByConnection(entry.Key, out PlayerState? state))
            {
                this.PushTotalsIfDue(state, entry.Value);
            }
        }
    }

    // Looks again, and sends at most, every half second.
    private void PushTotalsIfDue(PlayerState state, StorageWatcher watcher)
    {
        ulong tick = _clock.CurrentTick;
        if (tick < watcher.NextTick)
        {
            return;
        }

        watcher.NextTick = tick + (ulong)Math.Max(1, (_tickRate + 1) / 2);
        this.CollectTotals(state, watcher.Purpose);
        if (watcher.Sent && Same(watcher.Last, _sorted))
        {
            return;
        }

        watcher.Sent = true;
        watcher.Last.Clear();
        watcher.Last.AddRange(_sorted);
        NearbyItemWire[] items = new NearbyItemWire[_sorted.Count];
        for (int i = 0; i < _sorted.Count; i++)
        {
            (ushort itemId, int total) = _sorted[i];
            items[i] = new NearbyItemWire { ItemId = itemId, Total = total };
        }

        _outbound.Pending.NearbyStorages.Add(new OutboundNearbyStorage(state.Session.ConnectionId, items));
    }

    private void CollectTotals(PlayerState state, StorageWatchPurpose purpose)
    {
        _totals.Clear();
        _sorted.Clear();
        if (state.IsDead || !_simulation.Entities.HasTransform(state.Entity))
        {
            return;
        }

        // A building window measures Storeroom chests from the player: the site is not chosen yet.
        Vector2 position = _simulation.Entities.GetTransform(state.Entity).Position;
        ChestReach reach = purpose == StorageWatchPurpose.Building
            ? _goods.SearchFromSiteLocked(state, TileSpace.TileOf(position.X, _tileSize), TileSpace.TileOf(position.Y, _tileSize))
            : _goods.SearchFromStationLocked(state);
        _goods.AddTotalsLocked(in reach, _totals);

        foreach (KeyValuePair<ushort, long> total in _totals)
        {
            _sorted.Add((total.Key, (int)Math.Min(total.Value, int.MaxValue)));
        }

        _sorted.Sort(static (a, b) => a.ItemId.CompareTo(b.ItemId));
        if (_sorted.Count > MaxStorageEntries)
        {
            _sorted.RemoveRange(MaxStorageEntries, _sorted.Count - MaxStorageEntries);
        }
    }

    private static bool Same(List<(ushort ItemId, int Total)> a, List<(ushort ItemId, int Total)> b)
    {
        if (a.Count != b.Count)
        {
            return false;
        }

        for (int i = 0; i < a.Count; i++)
        {
            if (a[i] != b[i])
            {
                return false;
            }
        }

        return true;
    }

    private sealed class StorageWatcher
    {
        public StorageWatchPurpose Purpose;
        public bool Sent;
        public ulong NextTick;
        public List<(ushort ItemId, int Total)> Last { get; } = new(32);
    }
}
