// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication.Messages;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using Carbon.Items.Enhancement;

namespace Carbon.Application.World;

public sealed partial class AuthoritativeWorld
{
    /// <summary>Seconds between two Renewal Weave repairs.</summary>
    private const float MendIntervalSeconds = 60f;

    /// <summary>The most Second Wind lines summed over every worn piece can add to stamina regeneration (ADR-052).</summary>
    private const float MaxEnchantStaminaRegen = 0.3f;

    /// <summary>
    /// Once a minute, each worn or held item with a Renewal Weave line (ADR-052) restores its per-minute durability, up to
    /// its maximum. A broken item (0 durability) is gone (ADR-035) and an item above the player's level gives nothing, so
    /// the line slows wear down without replacing material repair (ADR-028). Allocation-free; tick only.
    /// </summary>
    private void MendEnchantedGearLocked(PlayerState state, float deltaSeconds)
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

        float perMinute = _itemRules.Enchantments.SumEffect(in slot, EnchantEffect.SelfRepairPerMinute);
        if (perMinute <= 0f ||
            !_itemRules.Items.TryGet(slot.ItemId, out ItemArchetype? def) ||
            def.MaxDurability <= 0f ||
            state.Level < def.RequiredLevel)
        {
            return;
        }

        float max = ItemEnhancementPolicy.GetEffectiveMaxDurability(_itemRules, def, slot.UpgradeLevel);
        if (slot.Durability >= max)
        {
            return;
        }

        ItemSlot mended = slot with { Durability = MathF.Min(max, slot.Durability + perMinute) };
        state.Inventory.SetSlot(slotIndex, in mended);
        _outbound.Pending.SlotChanges.Add(new OutboundSlotChange(state.Session.ConnectionId, (ushort)slotIndex, mended));
        this.MarkCharacterDirtyLocked(state, inventoryChanged: true);
    }
}
