// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Items.S2C;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Items.Containers;
using Carbon.Items.Enchanting;
using Carbon.Items.Sockets;
using Carbon.Items.Enhancement;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Configuration.Synced;

namespace Carbon.Desktop.Networking.Player;

/// <summary>
/// Applies the server's <see cref="InventorySlotChanged"/> push to the local inventory and, once the first full
/// inventory has arrived, raises the gain popup or the forge message for it. The caller holds the world lock.
/// </summary>
internal static class InventorySlotApplier
{
    /// <summary>Writes the pushed slot and adds its feedback to the session's buffers.</summary>
    /// <param name="pkt">The push.</param>
    /// <param name="inventory">The local inventory.</param>
    /// <param name="inventoryLoaded">Whether the initial inventory sync has finished (no popups before it).</param>
    /// <param name="items">Item names.</param>
    /// <param name="playerPosition">The local player's world position.</param>
    /// <param name="combatEvents">Floating world text feed.</param>
    /// <param name="hudNotifications">HUD toast feed.</param>
    public static void Apply(
        InventorySlotChanged pkt,
        InventoryContainer inventory,
        bool inventoryLoaded,
        SyncedItemCatalog items,
        Vector2 playerPosition,
        List<CombatFeedbackEvent> combatEvents,
        List<HudNotice> hudNotifications)
    {
        if (pkt.SlotIndex >= inventory.Capacity)
        {
            return;
        }

        ItemSlot previous = inventory.GetSlot(pkt.SlotIndex);
        ItemSlot rawNext = pkt.ItemId == 0 || pkt.Count <= 0
            ? ItemSlot.Empty
            : new ItemSlot(
                pkt.ItemId,
                pkt.Count,
                0UL,
                pkt.Durability,
                FreshnessSeconds: pkt.FreshnessSeconds,
                Enchantments: new ItemEnchantments(pkt.EnchantLines, pkt.EnchantCount),
                Sockets: new ItemSockets(pkt.Sockets));
        ItemSlot next = rawNext.IsEmpty
            ? ItemSlot.Empty
            : ItemEnhancementPolicy.WithUpgradeLevel(in rawNext, pkt.UpgradeLevel);
        inventory.SetSlot(pkt.SlotIndex, in next);

        if (!inventoryLoaded || next.ItemId == 0 || next.Quantity <= 0)
        {
            return;
        }

        byte prevUpg = ItemEnhancementPolicy.GetUpgradeLevel(in previous);
        if (previous.ItemId == next.ItemId && pkt.UpgradeLevel > prevUpg)
        {
            string forgeMsg = GameText.Format("hud.item_forged", new TextArg("level", pkt.UpgradeLevel), new TextArg("item", items.GetDisplayName(next.ItemId)));
            combatEvents.Add(new CombatFeedbackEvent(
                playerPosition + new Vector2(0f, -14f),
                pkt.UpgradeLevel,
                IsCritical: true,
                IsHeal: true,
                Label: forgeMsg));
            hudNotifications.Add(HudNotice.Success(forgeMsg));
            return;
        }

        int gained = previous.ItemId == next.ItemId
            ? Math.Max(0, next.Quantity - previous.Quantity)
            : next.Quantity;

        if (gained > 0)
        {
            string popup = $"+{gained} {items.GetDisplayName(next.ItemId)}";
            combatEvents.Add(new CombatFeedbackEvent(
                playerPosition + new Vector2(0f, -12f),
                gained,
                IsCritical: false,
                IsHeal: true,
                Label: popup));
            hudNotifications.Add(HudNotice.Success(popup));
        }
    }
}
