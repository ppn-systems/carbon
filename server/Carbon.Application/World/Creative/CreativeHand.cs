// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;
using Carbon.Application.World.Replication;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items.Creative;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Creative;

namespace Carbon.Application.World.Creative;

/// <summary>
/// The creative hand on a player's bag (ADR-078): put into a slot, add to the bag, clear it. The command executor has
/// refused a frozen bag before it gets here.
/// </summary>
internal sealed class CreativeHand(
    Lock gate,
    PlayerRegistry players,
    WorldTables tables,
    BagReplicator replicator,
    ICharacterChanges characters,
    CharacterProgressionService progression,
    IWornGear gear)
{
    private readonly List<(ushort SlotIndex, ItemSlot Slot)> _changed = new(8);

    /// <summary>Does <paramref name="operation"/>, tells the changed slots in slot order, or changes nothing.</summary>
    public OpStatus TryDo(ulong connectionId, ushort itemId, ushort quantity, ushort targetSlot, CreativeInventoryOp operation)
    {
        lock (gate)
        {
            if (!players.TryGetByConnection(connectionId, out PlayerState? state) || state.IsDead || !state.IsCreative)
            {
                return OpStatus.Forbidden;
            }

            Span<ItemSlot> before = stackalloc ItemSlot[state.Inventory.Capacity];
            state.Inventory.Slots.CopyTo(before);
            Span<ItemSlot> buffer = stackalloc ItemSlot[state.Inventory.Capacity];
            InventoryDraft draft = InventoryDraft.Begin(before, buffer);
            OpStatus applied = this.Apply(in draft, itemId, quantity, targetSlot, operation);
            if (applied != OpStatus.Ok)
            {
                return applied;
            }

            draft.CommitTo(state.Inventory);
            _changed.Clear();
            InventorySlotRules.CollectModifiedSlots(before, state.Inventory.Slots, _changed);

            // A slot that was given a stack is told even when it held the same one.
            if (operation == CreativeInventoryOp.SetSlot && itemId != 0 && quantity != 0 && _changed.Count == 0)
            {
                _changed.Add((targetSlot, state.Inventory.GetSlot(targetSlot)));
            }

            if (_changed.Count > 0)
            {
                this.Tell(state);
            }
        }

        return OpStatus.Ok;
    }

    private OpStatus Apply(in InventoryDraft draft, ushort itemId, ushort quantity, ushort targetSlot, CreativeInventoryOp operation)
    {
        switch (operation)
        {
            case CreativeInventoryOp.ClearBackpack:
                CreativeBag.Clear(in draft);
                return OpStatus.Ok;

            case CreativeInventoryOp.SetSlot:
                return CreativeBag.TrySetSlot(tables.ItemRules, in draft, targetSlot, itemId, quantity) ? OpStatus.Ok : OpStatus.Invalid;

            case CreativeInventoryOp.AddToBag:
                return CreativeBag.TryAdd(tables.ItemRules, in draft, itemId, quantity) switch
                {
                    CreativeAdd.Added => OpStatus.Ok,
                    CreativeAdd.NoRoom => OpStatus.InventoryFull,
                    CreativeAdd.UnknownItem or _ => OpStatus.Invalid,
                };

            default:
                return OpStatus.Invalid;
        }
    }

    private void Tell(PlayerState state)
    {
        characters.MarkDirty(state, inventoryChanged: true);
        progression.RecomputeDerivedStats(state);
        state.IsStatsDirty = true;
        for (int i = 0; i < _changed.Count; i++)
        {
            replicator.StageSlot(state, _changed[i].SlotIndex);
        }

        for (int i = 0; i < _changed.Count; i++)
        {
            ushort slot = _changed[i].SlotIndex;
            if (slot == state.Session.SelectedHotbarSlot || slot >= PlayerInventoryLayout.BagLimit)
            {
                gear.BroadcastEquipment(state);
                return;
            }
        }
    }
}
