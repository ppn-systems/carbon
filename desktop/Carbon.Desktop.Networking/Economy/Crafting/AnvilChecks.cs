// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Player.Inventory;
using Carbon.Economy.Enchanting;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Enhancement;

namespace Carbon.Desktop.Networking.Economy.Crafting;

/// <summary>
/// What would make a request to the anvil pointless. It only spares a question: the server checks every cost again.
/// </summary>
/// <param name="items">The item rules in use.</param>
/// <param name="bag">The bag the items and costs are in.</param>
/// <param name="purse">The hero's gold.</param>
/// <param name="feedback">Where notices go.</param>
internal sealed class AnvilChecks(SyncedItemCatalog items, InventoryBag bag, HeroPurse purse, SessionFeedback feedback)
{
    private readonly SyncedItemCatalog _items = items ?? throw new ArgumentNullException(nameof(items));
    private readonly InventoryBag _bag = bag ?? throw new ArgumentNullException(nameof(bag));
    private readonly HeroPurse _purse = purse ?? throw new ArgumentNullException(nameof(purse));
    private readonly SessionFeedback _feedback = feedback ?? throw new ArgumentNullException(nameof(feedback));

    /// <summary>Gets whether an upgrade is worth asking for; a missing cost is told to the player.</summary>
    public bool MayUpgrade(ushort slotIndex, ushort protectionItemId)
    {
        if (slotIndex >= PlayerInventoryLayout.TotalCapacity)
        {
            return false;
        }

        // A local pre-check only avoids pointless requests; the server re-checks every cost and rolls the outcome.
        string? missing;
        lock (_bag.Gate)
        {
            ItemRules rules = _items.Rules;
            ItemSlot target = _bag.Container.GetSlot(slotIndex);
            if (!ItemEnhancementRules.TryGetStep(rules, in target, out EnhancementStep? step))
            {
                return false;
            }

            EnhancementStock stock = ItemEnhancementPolicy.CheckStock(_bag.Container.Slots, step, protectionItemId);
            missing = stock == EnhancementStock.MissingMaterial ? GameText.Get("forge.missing_materials")
                : _purse.Gold < step.Gold ? GameText.Get("forge.not_enough_gold")
                : stock == EnhancementStock.MissingProtection ? GameText.Get("forge.no_scroll")
                : null;

            if (missing is not null)
            {
                _feedback.Notices.Add(HudNotice.Warning(missing));
            }
        }

        return missing is null;

    }

    /// <summary>Gets whether an enchanting is worth asking for, and the item it is meant for.</summary>
    /// <remarks>A refusal shows only on the panel (dimmed button, red cost, shake), never as a HUD sentence.</remarks>
    public bool MayEnchant(ushort slotIndex, EnchantAction action, ushort scrollItemId, out ushort expectedItemId)
    {
        expectedItemId = 0;
        if (slotIndex >= PlayerInventoryLayout.TotalCapacity || scrollItemId == 0)
        {
            return false;
        }

        // A local pre-check only avoids pointless requests; the server re-checks everything and rolls the line (ADR-052).
        lock (_bag.Gate)
        {
            ItemRules rules = _items.Rules;
            ItemSlot target = _bag.Container.GetSlot(slotIndex);
            if (target.IsEmpty)
            {
                return false;
            }

            expectedItemId = (ushort)target.ItemId;
            int tier = rules.GetItemTier(target.ItemId);
            long gold = action == EnchantAction.Enchant
                ? rules.Enchantments.Cost.GetEnchantGold(tier, target.Enchantments.AppliedCount)
                : rules.Enchantments.Cost.GetServiceGold(tier, target.Enchantments.AppliedCount);
            if (_bag.Container.CountItem(scrollItemId) < 1 || _purse.Gold < gold)
            {
                return false;
            }
        }

        return true;
    }
}
