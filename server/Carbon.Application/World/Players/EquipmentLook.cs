// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items;
using Carbon.Items.Containers;
using Carbon.Items.Catalog;
using Carbon.Items.Enchanting;
using Carbon.Items.Enhancement;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Abstractions.World.Sinks;

namespace Carbon.Application.World.Players;

/// <summary>What other players see a player wear and hold, as replicated by <c>EntityEquipmentChanged</c>.</summary>
internal readonly record struct EquipmentLook(
    ulong NetworkId,
    ushort HeadId,
    ushort ChestId,
    ushort LegsId,
    ushort FeetId,
    ushort WeaponId,
    byte WeaponUpgrade,
    ushort Level,
    float MaxHealth,
    byte WeaponEnchantLines = 0,
    ArmorVfxSnapshot ArmorFx = default,
    ushort EquippedTitleId = 0)
{
    /// <summary>
    /// Captures the current look of <paramref name="state"/>: armor slots (with Cosmetic Wardrobe overrides),
    /// held hotbar item, level, max health, equipped title, and the held item's enchant aura.
    /// </summary>
    public static EquipmentLook Of(PlayerState state, EnchantmentCatalog enchantments)
    {
        ArgumentNullException.ThrowIfNull(enchantments);
        InventoryContainer inventory = state.Inventory;
        ItemSlot held = state.Session.SelectedHotbarSlot < inventory.Capacity
            ? inventory.GetSlot(state.Session.SelectedHotbarSlot)
            : ItemSlot.Empty;
        ItemSlot head = inventory.GetSlot(PlayerInventoryLayout.HeadSlot);
        ItemSlot chest = inventory.GetSlot(PlayerInventoryLayout.ChestSlot);
        ItemSlot legs = inventory.GetSlot(PlayerInventoryLayout.LegsSlot);
        ItemSlot feet = inventory.GetSlot(PlayerInventoryLayout.FeetSlot);

        ushort cosHead = state.Codex.CosmeticHeadId;
        ushort cosChest = state.Codex.CosmeticChestId;
        ushort cosLegs = state.Codex.CosmeticLegsId;
        ushort cosFeet = state.Codex.CosmeticFeetId;

        return new EquipmentLook(
            state.Session.PlayerNetworkId,
            CosmeticSlotIds.ResolveVisualItemId((ushort)head.ItemId, cosHead),
            CosmeticSlotIds.ResolveVisualItemId((ushort)chest.ItemId, cosChest),
            CosmeticSlotIds.ResolveVisualItemId((ushort)legs.ItemId, cosLegs),
            CosmeticSlotIds.ResolveVisualItemId((ushort)feet.ItemId, cosFeet),
            (ushort)held.ItemId,
            ItemEnhancementPolicy.GetUpgradeLevel(in held),
            state.Level,
            state.Stats.MaxHealth,
            enchantments.GetGlow(held.Enchantments).Pack(),
            new ArmorVfxSnapshot(
                HeadLevel: cosHead == CosmeticSlotIds.None ? head.UpgradeLevel : (byte)0,
                HeadGlow: cosHead == CosmeticSlotIds.None ? enchantments.GetGlow(head.Enchantments).Pack() : (byte)0,
                ChestLevel: cosChest == CosmeticSlotIds.None ? chest.UpgradeLevel : (byte)0,
                ChestGlow: cosChest == CosmeticSlotIds.None ? enchantments.GetGlow(chest.Enchantments).Pack() : (byte)0,
                LegsLevel: cosLegs == CosmeticSlotIds.None ? legs.UpgradeLevel : (byte)0,
                LegsGlow: cosLegs == CosmeticSlotIds.None ? enchantments.GetGlow(legs.Enchantments).Pack() : (byte)0,
                FeetLevel: cosFeet == CosmeticSlotIds.None ? feet.UpgradeLevel : (byte)0,
                FeetGlow: cosFeet == CosmeticSlotIds.None ? enchantments.GetGlow(feet.Enchantments).Pack() : (byte)0),
            state.Codex.EquippedTitleId);
    }

    /// <summary>Sends this look to <paramref name="recipients"/>.</summary>
    public void SendTo(IEntityReplicationSink sink, ReadOnlySpan<ulong> recipients) =>
        sink.SendEntityEquipmentChanged(
            recipients,
            this.NetworkId,
            this.HeadId,
            this.ChestId,
            this.LegsId,
            this.FeetId,
            this.WeaponId,
            this.WeaponUpgrade,
            this.Level,
            this.MaxHealth,
            this.WeaponEnchantLines,
            this.ArmorFx,
            this.EquippedTitleId);
}
