// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Primitives.Random;

namespace Carbon.Items.Enchanting;

/// <summary>Draws enchantment lines and their ranks from an <see cref="EnchantmentCatalog"/>. Allocation-free.</summary>
public static class EnchantPool
{
    /// <summary>
    /// Picks one enchant for <paramref name="item"/> from the weighted pool of enchants that fit it and can still be
    /// added, then rolls its rank on <paramref name="rankWeights"/> and lowers it to the enchant's max rank and to the
    /// highest rank that still fits the category budget. Allocation-free.
    /// </summary>
    /// <param name="catalog">The enchantments.</param>
    /// <param name="item">Item archetype.</param>
    /// <param name="itemTier">Item tier.</param>
    /// <param name="lines">Current lines.</param>
    /// <param name="rankWeights">Rank weights I..V of the scroll.</param>
    /// <param name="random">Server roll stream.</param>
    /// <param name="line">The rolled line.</param>
    /// <returns><see langword="false"/> when the pool is empty (nothing rolled, the stream is untouched).</returns>
    public static bool TryRollLine(EnchantmentCatalog catalog, ItemArchetype item, int itemTier, in ItemEnchantments lines, ReadOnlySpan<int> rankWeights, ref DeterministicRandom random, out EnchantLine line)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(item);
        line = default;
        int total = PoolWeight(catalog, item, itemTier, in lines);
        if (total <= 0)
        {
            return false;
        }

        WeightedPick pick = WeightedPick.Draw(total, ref random);
        EnchantDefinition? chosen = null;
        foreach (EnchantDefinition def in catalog.All)
        {
            if (def.Weight > 0 && EnchantmentCatalog.FitsItem(def, item, itemTier) && catalog.CanAdd(def, in lines))
            {
                if (pick.Takes(def.Weight))
                {
                    chosen = def;
                    break;
                }
            }
        }

        if (chosen is null)
        {
            return false;
        }

        float room = catalog.GetBudget(chosen.Category) - catalog.GetUsedBudget(in lines, chosen.Category);
        line = new EnchantLine(chosen.Id, RollRank(chosen, rankWeights, room, ref random));
        return true;
    }

    /// <summary>Gets the total roll weight of the enchants that could be added to the item (0 = refused).</summary>
    /// <param name="catalog">The enchantments.</param>
    /// <param name="item">Item archetype.</param>
    /// <param name="itemTier">Item tier.</param>
    /// <param name="lines">Current lines.</param>
    /// <returns>The pool weight.</returns>
    public static int PoolWeight(EnchantmentCatalog catalog, ItemArchetype item, int itemTier, in ItemEnchantments lines)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(item);
        int total = 0;
        foreach (EnchantDefinition def in catalog.All)
        {
            if (def.Weight > 0 && EnchantmentCatalog.FitsItem(def, item, itemTier) && catalog.CanAdd(def, in lines))
            {
                total += def.Weight;
            }
        }

        return total;
    }

    /// <summary>
    /// Rolls a rank on <paramref name="rankWeights"/>, then lowers it to <paramref name="def"/>'s max rank and to the
    /// highest rank whose budget fits <paramref name="budgetRoom"/> (never below I).
    /// </summary>
    /// <param name="def">Enchant.</param>
    /// <param name="rankWeights">Weights of ranks I..V.</param>
    /// <param name="budgetRoom">Budget points still free in the enchant's category.</param>
    /// <param name="random">Roll stream.</param>
    /// <returns>The rank.</returns>
    public static byte RollRank(EnchantDefinition def, ReadOnlySpan<int> rankWeights, float budgetRoom, ref DeterministicRandom random)
    {
        ArgumentNullException.ThrowIfNull(def);
        int total = 0;
        for (int i = 0; i < rankWeights.Length; i++)
        {
            total += rankWeights[i];
        }

        byte rank = 1;
        if (total > 0)
        {
            WeightedPick pick = WeightedPick.Draw(total, ref random);
            for (int i = 0; i < rankWeights.Length; i++)
            {
                if (pick.Takes(rankWeights[i]))
                {
                    rank = (byte)(i + 1);
                    break;
                }
            }
        }

        rank = Math.Min(rank, def.MaxRank);
        while (rank > 1 && def.BudgetAt(rank) > budgetRoom + 1e-4f)
        {
            rank--;
        }

        return rank;
    }
}
