// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Economy.Enchanting;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;

namespace Carbon.Desktop.Hud.Crafting.Enchanting;

/// <summary>
/// The rules of the enchant tab (ADR-052): the scroll a choice stands for, what the action costs on a piece and why it
/// cannot run. Nothing is drawn and nothing rolled here; the server validates, spends and rolls.
/// </summary>
internal static class EnchantPlanner
{
    /// <summary>Gets the action the choice performs.</summary>
    public static EnchantAction ActionOf(int choice) => choice switch
    {
        3 => EnchantAction.Cleanse,
        4 => EnchantAction.Reroll,
        _ => EnchantAction.Enchant,
    };

    /// <summary>Gets the scroll item of choice <paramref name="choice"/> (0 when the config has none).</summary>
    public static uint ScrollOf(EnchantmentCatalog catalog, int choice)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return choice switch
        {
            0 => catalog.Scrolls.GetScrollItemId(ScrollGrade.Minor),
            1 => catalog.Scrolls.GetScrollItemId(ScrollGrade.Greater),
            2 => catalog.Scrolls.GetScrollItemId(ScrollGrade.Ancient),
            3 => catalog.Scrolls.CleansingScrollId,
            4 => catalog.Scrolls.RerollScrollId,
            _ => 0U,
        };
    }

    /// <summary>Gets how many of an item the bag holds.</summary>
    public static int Carried(ReadOnlySpan<ItemSlot> slots, uint itemId) =>
        InventoryContainer.CountItem(slots[..PlayerInventoryLayout.BagLimit], itemId);

    /// <summary>Gets the gold the action takes on <paramref name="target"/>.</summary>
    public static long Price(ItemRules rules, in ItemSlot target, EnchantAction action)
    {
        ArgumentNullException.ThrowIfNull(rules);
        if (target.IsEmpty)
        {
            return 0;
        }

        int tier = rules.GetItemTier(target.ItemId);
        int applied = target.Enchantments.AppliedCount;
        return action == EnchantAction.Enchant ? rules.Enchantments.Cost.GetEnchantGold(tier, applied) : rules.Enchantments.Cost.GetServiceGold(tier, applied);
    }

    /// <summary>Gets the text key of why the picked action cannot run on <paramref name="target"/> (the server re-checks).</summary>
    /// <param name="rules">The synced rules.</param>
    /// <param name="slots">What is carried.</param>
    /// <param name="economy">The gold and the station.</param>
    /// <param name="target">The piece.</param>
    /// <param name="choice">The picked scroll choice.</param>
    /// <param name="line">The picked line, -1 for none.</param>
    public static string? Reason(ItemRules rules, ReadOnlySpan<ItemSlot> slots, IWorldEconomyView economy, in ItemSlot target, int choice, int line)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(economy);
        if (target.IsEmpty || !rules.Items.TryGet(target.ItemId, out ItemArchetype? item))
        {
            return "forge.no_gear";
        }

        if (!economy.IsNearForgeStation())
        {
            return "forge.station_missing";
        }

        EnchantmentCatalog catalog = rules.Enchantments;
        uint scroll = ScrollOf(catalog, choice);
        if (scroll == 0U || Carried(slots, scroll) < 1)
        {
            return "enchanting.no_scroll";
        }

        int tier = rules.GetItemTier(target.ItemId);
        ItemEnchantments lines = target.Enchantments;
        EnchantAction action = ActionOf(choice);
        long price = Price(rules, in target, action);
        if (action != EnchantAction.Enchant)
        {
            return line < 0 || line >= lines.Count ? "enchanting.pick_line"
                : economy.LocalPlayerGold < price ? "forge.not_enough_gold"
                : null;
        }

        return !catalog.Scrolls.ScrollReachesTier(scroll, tier) ? "enchanting.scroll.too_weak"
            : lines.Count >= catalog.GetMaxLines(tier) ? "enchanting.cap_reached"
            : EnchantPool.PoolWeight(catalog, item, tier, in lines) <= 0 ? "enchanting.pool_empty"
            : economy.LocalPlayerGold < price ? "forge.not_enough_gold"
            : null;
    }
}
