// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Hud.Crafting.Forge;
using Carbon.Economy.Enhancement;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enhancement;

namespace Carbon.Desktop.Hud.Crafting.Enhancing;

/// <summary>
/// The rules of the enhance tab (ADR-024), from the synced tables: what the next step is, what a picked protection scroll
/// changes and why the forge cannot start. Nothing is drawn and nothing rolled here; the server rolls.
/// </summary>
internal static class EnhancePlanner
{
    /// <summary>Reads the piece in <paramref name="item"/>.</summary>
    /// <param name="rules">The synced rules.</param>
    /// <param name="slots">What is carried.</param>
    /// <param name="item">The chosen piece.</param>
    /// <param name="choice">The picked protection chip, -1 for none.</param>
    /// <param name="nearForge">Whether a station is in reach.</param>
    /// <param name="gold">The hero's gold.</param>
    /// <param name="heldScrollId">For a piece in work, the scroll the attempt spent, carried or not; null otherwise.</param>
    public static EnhancePlan Plan(
        ItemRules rules, ReadOnlySpan<ItemSlot> slots, in ItemSlot item, int choice, bool nearForge, long gold, uint? heldScrollId = null)
    {
        ArgumentNullException.ThrowIfNull(rules);
        byte level = item.IsEmpty ? (byte)0 : ItemEnhancementPolicy.GetUpgradeLevel(in item);
        if (!ItemEnhancementRules.TryGetStep(rules, in item, out EnhancementStep? step))
        {
            return new EnhancePlan(null, level, default, 0, null, false, 0, 0, false, 0);
        }

        EnhancementTable table = rules.Enhancement;
        EnhancementProtection? picked = heldScrollId is { } held
            ? Find(table, held)
            : PickedScroll(table, step, choice);
        bool carried = picked is { } scroll && (heldScrollId is not null || InventoryContainer.CountItem(slots, scroll.ItemId) > 0);
        uint scrollId = picked?.ItemId ?? 0U;
        ForgeOdds odds = ForgeOdds.Of(step.GetOdds(carried ? picked : null));

        bool wearOnly = ItemEnhancementRules.TryGetWearOnly(rules, item.ItemId, out ItemArchetype? gear) && gear is not null;
        long now = wearOnly
            ? (long)MathF.Round(ItemEnhancementRules.GetEffectiveMaxDurability(rules, gear!, level))
            : (long)(ItemEnhancementRules.GetStatMultiplier(rules, level) * 100);
        long next = wearOnly
            ? (long)MathF.Round(ItemEnhancementRules.GetEffectiveMaxDurability(rules, gear!, (byte)(level + 1)))
            : (long)(ItemEnhancementRules.GetStatMultiplier(rules, (byte)(level + 1)) * 100);

        string? reason = !nearForge ? "forge.station_missing"
            : picked is not null && !carried ? "forge.no_scroll"
            : ItemEnhancementPolicy.CheckStock(slots, step, scrollId) != EnhancementStock.Ok ? "forge.missing_materials"
            : gold < step.Gold ? "forge.not_enough_gold"
            : null;
        int payable = ForgeSeries.CountPayable(slots, step, picked is not null ? scrollId : 0U, gold);
        return new EnhancePlan(step, level, odds, scrollId, reason, wearOnly, now, next, gold >= step.Gold, payable);
    }

    /// <summary>Gets the chip's scroll, when it applies to <paramref name="step"/>.</summary>
    public static EnhancementProtection? PickedScroll(EnhancementTable table, EnhancementStep step, int choice)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(step);
        return choice >= 0 && choice < table.Protections.Length && table.Protections[choice].AppliesTo(step) ? table.Protections[choice] : null;
    }

    /// <summary>Gets whether protection chip <paramref name="index"/> (-1: no scroll) can be picked for a risky step.</summary>
    public static bool CanPickProtection(EnhancementTable table, EnhancementStep step, ReadOnlySpan<ItemSlot> slots, int index)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(step);
        return index < 0 || (table.Protections[index].AppliesTo(step) && InventoryContainer.CountItem(slots, table.Protections[index].ItemId) > 0);
    }

    /// <summary>Gets how many of a material the step takes with the picked scroll.</summary>
    public static int Needed(Carbon.Items.Crafting.RecipeIngredient material, uint scrollItemId) =>
        ItemEnhancementPolicy.NeededQuantity(material, scrollItemId);

    private static EnhancementProtection? Find(EnhancementTable table, uint itemId)
    {
        foreach (EnhancementProtection protection in table.Protections)
        {
            if (protection.ItemId == itemId)
            {
                return protection;
            }
        }

        return null;
    }
}
