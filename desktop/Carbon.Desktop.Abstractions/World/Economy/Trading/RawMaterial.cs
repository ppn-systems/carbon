// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Inventory;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Abstractions.World.Economy.Trading;

/// <summary>
/// A raw material, which "Add raw materials" stages: a common or uncommon resource that is not a gem, scroll, token, seed
/// or boss trophy.
/// </summary>
internal static class RawMaterial
{
    public static bool Includes(ItemCatalogEntry entry)
    {
        if (entry.Category != ItemCategory.Resource || entry.Rarity > ItemRarity.Uncommon)
        {
            return false;
        }

        for (int i = 0; i < entry.Tags.Count; i++)
        {
            if (entry.Tags[i] is "gem" or "enchanting" or "enhancement" or "token" or "seed" or "boss")
            {
                return false;
            }
        }

        return true;
    }
}
