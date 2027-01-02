// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items.Inventory;
using Carbon.Items.Definitions;

namespace Carbon.Items.Catalog;

/// <summary>What an item's catalog entry says about consuming it.</summary>
public static class ConsumableRules
{
    /// <summary>The tag of a consumable that is drunk.</summary>
    public const string DrinkTag = "potion";

    /// <summary>The tag of a map that leads to a hiding place.</summary>
    public const string TreasureMapTag = "treasure_map";

    /// <summary>The tag of the bait of <c>pets.json</c>, which is server-only.</summary>
    public const string TamingTreatTag = "taming_treat";

    /// <summary>Gets what using the consumable does, in the order the server asks. A meal is <c>food.json</c>'s to know.</summary>
    public static ConsumableUseKind UseOf(ItemArchetype item, ItemCatalogEntry entry)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(entry);
        if (item.Category != ItemCategory.Consumable || item.Firework > 0 || item.Charge is not null)
        {
            return ConsumableUseKind.None;
        }

        if (HasTag(entry, TamingTreatTag))
        {
            return ConsumableUseKind.TamingTreat;
        }

        if (HasTag(entry, TreasureMapTag))
        {
            return ConsumableUseKind.TreasureMap;
        }

        if (item.UnlocksSkillId > 0)
        {
            return ConsumableUseKind.SkillScroll;
        }

        bool takesEffect = item.ResetsAttributes || item.StartsDefence || item.CallsWorldBoss || item.TriggersHomeRecall ||
            item.HealHealth > 0f || item.RestoreMana > 0f || item.RestoreStamina > 0f ||
            !string.IsNullOrEmpty(item.GrantsStatusEffect) || item.CleansesStatusEffects.Count > 0;
        return takesEffect ? ConsumableUseKind.Dose : ConsumableUseKind.None;
    }

    /// <summary>
    /// Gets whether a hand may use the item in a town. A town refuses every blow (ADR-109 D5): only a firework, which is
    /// for the eyes, and a skill scroll, which is learned from, get through. The server and the client ask here.
    /// </summary>
    public static bool IsUsableInTown(ItemArchetype item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return item.Category == ItemCategory.Consumable && (item.Firework > 0 || item.UnlocksSkillId > 0 || item.BagPlaces > 0);
    }

    /// <summary>Gets whether the item is drunk: a consumable tagged <see cref="DrinkTag"/>.</summary>
    public static bool IsDrink(ItemCatalogEntry item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return item.Category == ItemCategory.Consumable && HasTag(item, DrinkTag);
    }

    /// <summary>Gets whether the entry carries <paramref name="tag"/>.</summary>
    public static bool HasTag(ItemCatalogEntry item, string tag)
    {
        ArgumentNullException.ThrowIfNull(item);
        for (int i = 0; i < item.Tags.Count; i++)
        {
            if (string.Equals(item.Tags[i], tag, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
