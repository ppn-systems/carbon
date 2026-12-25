// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Contracts.Items;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Building.Defence;

namespace Carbon.Application.World.Defence;

/// <summary>
/// The war horns owed to the blowers of raids that a restart cancelled (ADR-096 D8). Each is given back once its blower
/// is in the world with room in a bag that is not locked. Call under the world lock.
/// </summary>
internal sealed class OwedHorns(
    RaidMarks marks, PlayerRegistry players, BagLocks bags, ICharacterChanges changes, OutboundTickBuffer outbound, WorldTables tables)
{
    private const string WarHornCode = "war_horn";

    private readonly List<(int X, int Y, ulong OwnerId)> _owed = new(4);
    private readonly List<(ushort SlotIndex, ItemSlot Slot)> _slots = new(4);
    private ItemSlot[] _before = [];

    /// <summary>Notes that the mark on the tile owes its blower a horn.</summary>
    public void Add(int tileX, int tileY, ulong ownerId) => _owed.Add((tileX, tileY, ownerId));

    /// <summary>Gets whether the post on the tile still owes a horn.</summary>
    public bool IsOwedAt(int tileX, int tileY)
    {
        foreach ((int x, int y, ulong _) in _owed)
        {
            if (x == tileX && y == tileY)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Gives back every horn that can be given now.</summary>
    public void ReturnLocked()
    {
        if (_owed.Count == 0 || !tables.ItemRules.ItemCatalog.TryGetByCode(WarHornCode, out ItemCatalogEntry? horn))
        {
            return;
        }

        for (int i = _owed.Count - 1; i >= 0; i--)
        {
            (int x, int y, ulong ownerId) = _owed[i];
            DefenceMark mark = marks.Of(x, y, ownerId);
            if (!mark.IsHornOwed)
            {
                _owed.RemoveAt(i);
                continue;
            }

            foreach (KeyValuePair<ulong, PlayerState> entry in players)
            {
                PlayerState state = entry.Value;
                if (state.SourceCharacter.Id != mark.CharacterId || bags.IsBagLocked(state.Session.ConnectionId))
                {
                    continue;
                }

                if (!this.TryPutInBag(state, horn))
                {
                    break;
                }

                marks.Set(x, y, mark.HornReturned());
                _owed.RemoveAt(i);
                outbound.Pending.DefenceStatuses.Add(new(
                    state.Session.ConnectionId,
                    new DefenceSnapshot(DefencePhase.Cancelled, x, y, 0, 0, 0, 0f, 0)));
                break;
            }
        }
    }

    private bool TryPutInBag(PlayerState state, ItemCatalogEntry horn)
    {
        if (_before.Length < state.Inventory.Capacity)
        {
            _before = new ItemSlot[state.Inventory.Capacity];
        }

        state.Inventory.Slots.CopyTo(_before);

        // Bag slots only: TryAdd would fill the helmet, armour and accessory slots too.
        int bagLimit = Math.Min(PlayerInventoryLayout.BagLimit, state.Inventory.Capacity);
        Span<ItemSlot> buffer = stackalloc ItemSlot[bagLimit];
        InventoryDraft draft = InventoryDraft.Begin(state.Inventory, buffer, bagLimit);
        if (draft.Add(new ItemSlot(horn.Id, 1), horn.MaxStack) != 0)
        {
            return false;
        }

        draft.CommitTo(state.Inventory);

        _slots.Clear();
        InventorySlotRules.CollectModifiedSlots(_before.AsSpan(0, state.Inventory.Capacity), state.Inventory.Slots, _slots);
        foreach ((ushort slot, ItemSlot item) in _slots)
        {
            outbound.Pending.SlotChanges.Add(new(state.Session.ConnectionId, slot, item));
        }

        changes.MarkDirty(state, inventoryChanged: true);
        changes.MarkExchanged(state);
        return true;
    }
}
