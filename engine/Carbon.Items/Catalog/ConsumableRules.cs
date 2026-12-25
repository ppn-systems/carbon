// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Items.Definitions;

namespace Carbon.Items.Catalog;

/// <summary>What an item's catalog entry says about consuming it.</summary>
public static class ConsumableRules
{
    /// <summary>The tag of a consumable that is drunk.</summary>
    public const string DrinkTag = "potion";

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
