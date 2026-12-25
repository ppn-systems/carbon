// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Codex;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Loot;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Economy;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;

namespace Carbon.Application.World.Fishing;

/// <summary>What a catch does to the fisher's bag: the fish goes in or drops, and every changed slot is told and saved.</summary>
internal sealed class CatchBag(
    CodexDiscoveries codex,
    GroundLootService groundLoot,
    WorldTables tables,
    OutboundTickBuffer outbound,
    ICharacterChanges characters,
    IWorldClock clock,
    ushort tickRate)
{
    private readonly List<(ushort SlotIndex, ItemSlot Slot)> _changedSlots = new(8);

    /// <summary>Puts one fish into the bag, or at <paramref name="feet"/> when it is full.</summary>
    public void StowLocked(PlayerState state, uint fishId, Vector2 feet)
    {
        ItemSlot fish = new(fishId, 1);
        int bagLimit = Math.Min(PlayerInventoryLayout.BagLimit, state.Inventory.Capacity);
        Span<ItemSlot> draftBuffer = stackalloc ItemSlot[bagLimit];
        InventoryDraft draft = InventoryDraft.Begin(state.Inventory, draftBuffer, bagLimit);
        if (draft.Add(in fish, tables.ItemRules.GetMaxStackSize(fishId)) == 0)
        {
            draft.CommitTo(state.Inventory);
            codex.RecordItemDiscoveredLocked(state, fishId);
            return;
        }

        // ADR-083 D7: a full bag drops the fish at the fisher's feet, reserved like kill loot.
        GameEconomy economy = tables.Economy!;
        LootClaim claim = LootClaim.FromRules(
            economy.Config.GroundLoot,
            state.SourceCharacter.Id,
            state.Session.PlayerNetworkId,
            clock.CurrentTick,
            tickRate);
        groundLoot.SpawnClaimed(feet, in fish, in claim);
    }

    /// <summary>Tells the fisher the slots that differ from <paramref name="before"/> and marks the character for saving.</summary>
    public void CommitLocked(PlayerState state, ReadOnlySpan<ItemSlot> before)
    {
        _changedSlots.Clear();
        InventorySlotRules.CollectModifiedSlots(before, state.Inventory.Slots, _changedSlots);
        outbound.StageSlotChanges(state.Session.ConnectionId, _changedSlots);
        characters.MarkDirty(state, inventoryChanged: _changedSlots.Count > 0);
    }
}
