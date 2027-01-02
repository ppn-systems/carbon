// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Economy.Gems;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;

namespace Carbon.App.Hud.Crafting.Gems;

/// <summary>What the bag holds for the combine tab (ADR-226): what can be combined, what it costs and from which slot.</summary>
internal static class CombineBag
{
    /// <summary>
    /// Gets the level a kind shows when the player picks it: the lowest that can be combined, else the lowest held, else
    /// level I.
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

    /// <summary>
    /// Gets the gem the tab opens on: the lowest that can be combined and paid for, else the lowest there are gems enough
    /// of, else the first held.
    /// </summary>
    public static Gem Opening(ItemRules rules, ReadOnlySpan<ItemSlot> slots, long gold)
    {
        Gem enough = default;
        for (int level = 1; level < Gem.Levels; level++)
        {
            for (int kind = 0; kind < Gem.Kinds; kind++)
            {
                Gem gem = Gem.Of((GemKind)kind, level);
                if (Count(rules, slots, gem) < rules.Gems.CombineCount)
                {
                    continue;
                }

                if (gold >= rules.Gems.GetCombineGold(level + 1))
                {
                    return gem;
                }

                enough = enough.IsValid ? enough : gem;
            }
        }

        if (enough.IsValid)
        {
            return enough;
        }

        for (int kind = 0; kind < Gem.Kinds; kind++)
        {
            if (GemPlanner.CarriedOfKind(rules, slots, (GemKind)kind) > 0)
            {
                return Gem.Of((GemKind)kind, DefaultLevel(rules, slots, (GemKind)kind));
            }
        }

        return Gem.Of(GemKind.Ruby, 1);
    }

    /// <summary>Writes the kinds the bag holds a gem of into <paramref name="kinds"/> and gets how many there are.</summary>
    public static int CarriedKinds(ItemRules rules, ReadOnlySpan<ItemSlot> slots, Span<GemKind> kinds)
    {
        int count = 0;
        for (int kind = 0; kind < Gem.Kinds; kind++)
        {
            if (GemPlanner.CarriedOfKind(rules, slots, (GemKind)kind) > 0)
            {
                kinds[count++] = (GemKind)kind;
            }
        }

        return count;
    }

    /// <summary>Writes the levels of <paramref name="kind"/> the bag holds into <paramref name="levels"/> and gets how many.</summary>
    public static int CarriedLevels(ItemRules rules, ReadOnlySpan<ItemSlot> slots, GemKind kind, Span<int> levels)
    {
        int count = 0;
        for (int level = 1; level <= Gem.Levels; level++)
        {
            if (Count(rules, slots, Gem.Of(kind, level)) > 0)
            {
                levels[count++] = level;
            }
        }

        return count;
    }

    public static int Count(ItemRules rules, ReadOnlySpan<ItemSlot> slots, Gem gem) => GemPlanner.Carried(slots, rules.Gems.ItemOf(gem));

    public static bool HoldsAny(ItemRules rules, ReadOnlySpan<ItemSlot> slots)
    {
        Span<GemKind> kinds = stackalloc GemKind[Gem.Kinds];
        return CarriedKinds(rules, slots, kinds) > 0;
    }

    /// <summary>Gets whether some gem of the bag can be combined with the gold there is.</summary>
    public static bool CanCombineSomething(ItemRules rules, ReadOnlySpan<ItemSlot> slots, long gold)
    {
        Gem gem = Opening(rules, slots, gold);
        return gem.Level < Gem.Levels && Count(rules, slots, gem) >= rules.Gems.CombineCount && gold >= rules.Gems.GetCombineGold(gem.Level + 1);
    }

    /// <summary>Gets what combining all of <paramref name="kind"/> would make and cost.</summary>
    public static CombineQuote QuoteAll(ItemRules rules, ReadOnlySpan<ItemSlot> slots, GemKind kind, long gold)
    {
        Span<int> held = stackalloc int[Gem.Levels];
        for (int level = 1; level <= Gem.Levels; level++)
        {
            held[level - 1] = Count(rules, slots, Gem.Of(kind, level));
        }

        Span<int> change = stackalloc int[Gem.Levels];
        return GemCombining.Quote(rules.Gems, held, gold, change);
    }

    /// <summary>Gets the first bag slot of <paramref name="itemId"/>, or -1.</summary>
    public static int SlotOf(ReadOnlySpan<ItemSlot> slots, uint itemId)
    {
        for (int i = 0; i < PlayerInventoryLayout.BagLimit && i < slots.Length; i++)
        {
            if (!slots[i].IsEmpty && slots[i].ItemId == itemId)
            {
                return i;
            }
        }

        return -1;
    }
}
