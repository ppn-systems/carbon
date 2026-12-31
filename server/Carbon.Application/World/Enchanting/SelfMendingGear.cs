// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Economy;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.Replication;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;

namespace Carbon.Application.World.Enchanting;

/// <summary>The worn gear that mends itself by its Renewal Weave lines (ADR-052).</summary>
internal sealed class SelfMendingGear(WorldTables tables, BagReplicator replicator, ICharacterChanges changes, BagLocks bags) : IGearMending
{
    /// <summary>Seconds between two Renewal Weave repairs.</summary>
    private const float MendIntervalSeconds = 60f;

    /// <summary>
    /// Once a minute, each worn or held item with a Renewal Weave line (ADR-052) restores its per-minute durability, up to
    /// its maximum. A broken item (0 durability) is gone (ADR-035) and an item above the player's level gives nothing, so
    /// the line slows wear down without replacing material repair (ADR-028). A locked bag (<see cref="BagLocks.IsBagLocked"/>) misses that minute. Allocation-free; tick only.
    /// </summary>
    public void MendEnchantedGearLocked(PlayerState state, float deltaSeconds)
    {
        if (state.IsDead)
        {
            return;
        }

        state.MendSeconds += deltaSeconds;
        if (state.MendSeconds < MendIntervalSeconds)
        {
            return;
        }

        state.MendSeconds -= MendIntervalSeconds;
        // A bag spoken for by a trade, a duel or a commit stays as it is; the next minute mends it.
        if (bags.IsBagLocked(state.Session.ConnectionId))
        {
            return;
        }

        InventoryContainer inventory = state.Inventory;
        for (int slot = PlayerInventoryLayout.HeadSlot; slot <= PlayerInventoryLayout.Accessory2Slot && slot < inventory.Capacity; slot++)
        {
            this.MendSlotLocked(state, slot);
        }

        if (state.Session.SelectedHotbarSlot < PlayerInventoryLayout.HotbarCount)
        {
            this.MendSlotLocked(state, state.Session.SelectedHotbarSlot);
        }
    }

    private void MendSlotLocked(PlayerState state, int slotIndex)
    {
        ItemSlot slot = state.Inventory.GetSlot(slotIndex);
        if (slot.IsEmpty || slot.Enchantments.PackedLines == 0UL || slot.Durability <= 0f)
        {
            return;
        }

        float perMinute = tables.ItemRules.Enchantments.SumEffect(in slot, EnchantEffect.SelfRepairPerMinute);
        if (perMinute <= 0f ||
            !tables.ItemRules.Items.TryGet(slot.ItemId, out ItemArchetype? def) ||
            def.MaxDurability <= 0f)
        {
            return;
        }

        float max = ItemEnhancementRules.GetEffectiveMaxDurability(tables.ItemRules, def, slot.UpgradeLevel);
        if (slot.Durability >= max)
        {
            return;
        }

        ItemSlot mended = slot with { Durability = MathF.Min(max, slot.Durability + perMinute) };
        state.Inventory.SetSlot(slotIndex, in mended);
        replicator.StageSlot(state, (ushort)slotIndex);
        changes.MarkDirty(state, inventoryChanged: true);
    }
}
