// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Abstractions.World.Storage;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Gameplay.Storage;

/// <summary>
/// "Take all" and "store what is already here" (ADR-072): one stack per request, the next only after the server's answer
/// has arrived and never sooner than <see cref="Interval"/>, which keeps under the transfer rate limit. It stops at the
/// first stack that cannot move.
/// </summary>
/// <param name="time">The clock that paces the requests.</param>
internal sealed class ChestBulkTransfer(TimeProvider time)
{
    /// <summary>UI: shortest time between two requests; the server allows 40 a second.</summary>
    public static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(100);

    /// <summary>UI: a request unanswered for this long was refused: a refusal changes no slot.</summary>
    public static readonly TimeSpan AnswerWait = TimeSpan.FromSeconds(3);

    private readonly TimeProvider _time = time ?? throw new ArgumentNullException(nameof(time));
    private ChestView? _sentView;
    private ItemSlot _sentItem;
    private int _sentSlot = -1;
    private long _sentAt;
    private bool _hasSent;

    /// <summary>Gets what is running.</summary>
    public ChestBulkKind Kind { get; private set; }

    /// <summary>Starts a run; one that is already running is replaced.</summary>
    public void Start(ChestBulkKind kind)
    {
        this.Stop();
        this.Kind = kind;
    }

    /// <summary>Ends the run.</summary>
    public void Stop()
    {
        this.Kind = ChestBulkKind.None;
        _sentView = null;
        _sentSlot = -1;
    }

    /// <summary>
    /// Once a frame: sends the next stack when it is due. Returns the locale key of the reason when the run ends early,
    /// else <see langword="null"/>.
    /// </summary>
    public string? Step(ChestView chest, ReadOnlySpan<ItemSlot> bag, IChestSession session, ItemRules rules, IReadOnlySet<uint>? favorites = null)
    {
        ArgumentNullException.ThrowIfNull(chest);
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(rules);
        if (this.Kind == ChestBulkKind.None)
        {
            return null;
        }

        bool take = this.Kind == ChestBulkKind.TakeAll;
        if (_sentSlot >= 0)
        {
            // Half of a double chest was removed: the slot asked about may be gone.
            if (chest.Slots.Length < _sentView!.Slots.Length)
            {
                this.Stop();
                return null;
            }

            ItemSlot now = take ? chest.Slots[_sentSlot] : bag[_sentSlot];
            bool answered = !ReferenceEquals(chest, _sentView) && (now.ItemId != _sentItem.ItemId || now.Quantity != _sentItem.Quantity);
            if (!answered)
            {
                if (_time.GetElapsedTime(_sentAt) < AnswerWait)
                {
                    return null;
                }

                this.Stop();
                return "chest.bulk_stopped";
            }

            _sentSlot = -1;
        }

        if (_hasSent && _time.GetElapsedTime(_sentAt) < Interval)
        {
            return null;
        }

        int slot = take ? NextInChest(chest) : NextToStore(chest, bag, favorites);
        if (slot < 0)
        {
            this.Stop();
            return null;
        }

        ItemSlot item = take ? chest.Slots[slot] : bag[slot];
        if (take ? !HasRoom(bag[..PlayerInventoryLayout.BagLimit], in item, rules) : !HasRoom(chest.Slots, in item, rules))
        {
            this.Stop();
            return take ? "chest.error.bag_full" : "chest.error.full";
        }

        bool sent = take
            ? session.TryTake((byte)slot, ushort.MaxValue, 0, (ushort)item.ItemId)
            : session.TryPut(byte.MaxValue, (ushort)slot, 0, (ushort)item.ItemId);
        if (!sent)
        {
            this.Stop();
            return null;
        }

        _sentView = chest;
        _sentItem = item;
        _sentSlot = slot;
        _sentAt = _time.GetTimestamp();
        _hasSent = true;
        return null;
    }

    /// <summary>Gets whether <paramref name="target"/> has a free slot or a stack that takes more of <paramref name="incoming"/>.</summary>
    public static bool HasRoom(ReadOnlySpan<ItemSlot> target, in ItemSlot incoming, ItemRules rules)
    {
        int maxStack = rules.GetMaxStackSize(incoming.ItemId);
        for (int i = 0; i < target.Length; i++)
        {
            ItemSlot slot = target[i];
            if (slot.IsEmpty || (incoming.IsStackable && slot.IsStackable && slot.ItemId == incoming.ItemId && slot.Quantity < maxStack))
            {
                return true;
            }
        }

        return false;
    }

    private static int NextInChest(ChestView chest)
    {
        for (int i = 0; i < chest.Slots.Length; i++)
        {
            if (!chest.Slots[i].IsEmpty)
            {
                return i;
            }
        }

        return -1;
    }

    // Only the backpack: what sits in the hotbar is in use. Favourites stay with the player.
    private static int NextToStore(ChestView chest, ReadOnlySpan<ItemSlot> bag, IReadOnlySet<uint>? favorites)
    {
        for (int i = PlayerInventoryLayout.HotbarCount; i < PlayerInventoryLayout.BagLimit; i++)
        {
            if (favorites?.Contains(bag[i].ItemId) == true)
            {
                continue;
            }

            for (int c = 0; !bag[i].IsEmpty && c < chest.Slots.Length; c++)
            {
                if (chest.Slots[c].ItemId == bag[i].ItemId && !chest.Slots[c].IsEmpty)
                {
                    return i;
                }
            }
        }

        return -1;
    }
}
