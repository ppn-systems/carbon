// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Common;
using Carbon.Items.Catalog;
using Carbon.Maps.Building.Storage;

namespace Carbon.Application.World.Storage;

// ADR-123: the totals of the chests in reach, pushed while a crafting or build window is open.
internal sealed partial class ChestService
{
    /// <summary>The most items one totals push lists.</summary>
    public const int MaxStorageEntries = 256;

    private readonly Dictionary<ulong, StorageWatcher> _watchers = new(8);
    private readonly Dictionary<ushort, long> _totals = new(64);
    private readonly List<(ushort ItemId, int Total)> _sorted = new(64);

    /// <summary>Starts or stops pushing the totals of the chests in reach (synchronous form for the tick and tests).</summary>
    public OpStatus WatchStorageLocked(ulong connectionId, bool watch)
    {
        if (!_players.TryGetByConnection(connectionId, out PlayerState? state))
        {
            return OpStatus.Forbidden;
        }

        if (!_watchers.TryGetValue(connectionId, out StorageWatcher? watcher))
        {
            if (!watch)
            {
                return OpStatus.Ok;
            }

            _watchers[connectionId] = watcher = new StorageWatcher();
        }

        watcher.Watching = watch;
        if (watch)
        {
            // A window that opens is told even when nothing changed since it was last open.
            watcher.Sent = false;
            this.PushTotalsIfDue(state, watcher);
        }

        return OpStatus.Ok;
    }

    private void TickWatchersLocked()
    {
        if (_watchers.Count == 0)
        {
            return;
        }

        foreach (KeyValuePair<ulong, StorageWatcher> entry in _watchers)
        {
            if (entry.Value.Watching && _players.TryGetByConnection(entry.Key, out PlayerState? state))
            {
                this.PushTotalsIfDue(state, entry.Value);
            }
        }
    }

    // Looks again, and sends at most, every half second.
    private void PushTotalsIfDue(PlayerState state, StorageWatcher watcher)
    {
        ulong tick = _currentTick();
        if (tick < watcher.NextTick)
        {
            return;
        }

        watcher.NextTick = tick + (ulong)Math.Max(1, (_tickRate + 1) / 2);
        this.CollectTotals(state);
        if (watcher.Sent && Same(watcher.Last, _sorted))
        {
            return;
        }

        watcher.Sent = true;
        watcher.Last.Clear();
        watcher.Last.AddRange(_sorted);
        ushort[] itemIds = new ushort[_sorted.Count];
        int[] totals = new int[_sorted.Count];
        for (int i = 0; i < _sorted.Count; i++)
        {
            (itemIds[i], totals[i]) = _sorted[i];
        }

        _outbound.Pending.NearbyStorages.Add(new OutboundNearbyStorage(state.Session.ConnectionId, itemIds, totals));
    }

    private void CollectTotals(PlayerState state)
    {
        _totals.Clear();
        _sorted.Clear();
        if (state.IsDead || !_simulation.Entities.HasTransform(state.Entity))
        {
            return;
        }

        (int anchorX, int anchorY) = this.StationAnchorLocked(state);
        this.FindInReachLocked(state, anchorX, anchorY);
        ItemRules rules = _itemRules();
        for (int c = 0; c < _reach.Count; c++)
        {
            if (!this.TryGetContents(_reach[c].TileX, _reach[c].TileY, out _, out ChestState? chest))
            {
                continue;
            }

            ReadOnlySpan<StoredItemSlot> slots = chest!.Slots;
            for (int i = 0; i < slots.Length; i++)
            {
                if (IsPlain(in slots[i], rules))
                {
                    _totals[slots[i].ItemId] = _totals.GetValueOrDefault(slots[i].ItemId) + slots[i].Quantity;
                }
            }
        }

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
        public bool Watching;
        public bool Sent;
        public ulong NextTick;
        public List<(ushort ItemId, int Total)> Last { get; } = new(32);
    }
}
