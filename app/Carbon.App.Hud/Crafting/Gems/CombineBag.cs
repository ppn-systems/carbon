// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;

namespace Carbon.App.Hud.Crafting.Gems;

/// <summary>What the bag holds for the combine page (ADR-226): what can be combined and from which slot.</summary>
internal static class CombineBag
{
    /// <summary>
    /// Gets the level a row shows before the player picks one: the lowest that can be combined, else the lowest held,
    /// else level I.
    /// </summary>
    public static int DefaultLevel(ItemRules rules, ReadOnlySpan<ItemSlot> slots, GemKind kind)
    {
        int held = 0;
        for (int level = 1; level < Gem.Levels; level++)
        {
            int count = Count(rules, slots, Gem.Of(kind, level));
            if (count >= rules.Gems.CombineCount)
            {
                return level;
            }

            held = held == 0 && count > 0 ? level : held;
        }

        return held > 0 ? held : Count(rules, slots, Gem.Of(kind, Gem.Levels)) > 0 ? Gem.Levels : 1;
    }

    public static int Count(ItemRules rules, ReadOnlySpan<ItemSlot> slots, Gem gem) => GemPlanner.Carried(slots, rules.Gems.ItemOf(gem));

    /// <summary>Gets whether one combination of <paramref name="gem"/> can be made.</summary>
    public static bool CanCombine(ItemRules rules, ReadOnlySpan<ItemSlot> slots, Gem gem) =>
        gem.Level < Gem.Levels && Count(rules, slots, gem) >= rules.Gems.CombineCount;

    /// <summary>Gets whether combining all of <paramref name="kind"/> would make anything.</summary>
    public static bool CanCombineAny(ItemRules rules, ReadOnlySpan<ItemSlot> slots, GemKind kind)
    {
        for (int level = 1; level < Gem.Levels; level++)
        {
            if (CanCombine(rules, slots, Gem.Of(kind, level)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Gets the first bag slot of <paramref name="gem"/>, or -1.</summary>
    public static int SlotOf(ItemRules rules, ReadOnlySpan<ItemSlot> slots, Gem gem)
    {
        uint item = rules.Gems.ItemOf(gem);
        for (int i = 0; i < PlayerInventoryLayout.BagLimit && i < slots.Length; i++)
        {
            if (!slots[i].IsEmpty && slots[i].ItemId == item)
            {
                return i;
            }
        }

        return -1;
    }
}
