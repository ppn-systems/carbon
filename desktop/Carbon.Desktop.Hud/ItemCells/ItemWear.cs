// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enhancement;
using Carbon.Items.Repair;

namespace Carbon.Desktop.Hud.ItemCells;

/// <summary>How worn a piece is: the share of its durability and the colour of that share, one answer for every view.</summary>
internal readonly record struct ItemWear(float Share, ColorRgba Color)
{
    /// <summary>Gets the colour of a share of durability, for a gauge that moves.</summary>
    public static ColorRgba ColorOf(RepairTable repair, float share) => DurabilityBarStyle.GetFill(repair, share, 1f);

    /// <summary>Gets the wear of <paramref name="item"/>, or nothing when it cannot wear or is whole.</summary>
    public static ItemWear? Of(ItemRules rules, in ItemSlot item)
    {
        ArgumentNullException.ThrowIfNull(rules);
        if (item.IsEmpty || !rules.Items.TryGet(item.ItemId, out ItemArchetype? def) || def.MaxDurability <= 0f)
        {
            return null;
        }

        float max = MathF.Max(1f, ItemEnhancementPolicy.GetEffectiveMaxDurability(rules, def, ItemEnhancementPolicy.GetUpgradeLevel(in item)));
        float share = Math.Clamp(item.Durability / max, 0f, 1f);
        return share >= 1f ? null : new ItemWear(share, DurabilityBarStyle.GetFill(rules.Repair, item.Durability, max));
    }
}
