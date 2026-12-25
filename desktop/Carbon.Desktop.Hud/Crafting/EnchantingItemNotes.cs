// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>
/// The words about an item's enchantments: its tier and line count, the three budgets, how many enchantments can still
/// roll, and each line's name and effect. Built again only when the item, the tables or the language change.
/// </summary>
internal sealed class EnchantingItemNotes
{
    private (uint Item, ItemEnchantments Lines, ItemRules? Rules, int Language) _key;

    /// <summary>Gets "Tier 3, lines 2/3".</summary>
    public string Head { get; private set; } = string.Empty;

    /// <summary>Gets one line per category budget.</summary>
    public string[] Budgets { get; } = [string.Empty, string.Empty, string.Empty];

    /// <summary>Gets how many enchantments can still roll, or why none can.</summary>
    public string Pool { get; private set; } = string.Empty;

    /// <summary>Gets each line's name with its rank; empty past the item's lines.</summary>
    public string[] Names { get; } = new string[ItemEnchantments.MaxLines];

    /// <summary>Gets each line's effect on this item; empty past the item's lines.</summary>
    public string[] Effects { get; } = new string[ItemEnchantments.MaxLines];

    public void Read(ItemRules rules, in ItemSlot item)
    {
        ArgumentNullException.ThrowIfNull(rules);
        (uint, ItemEnchantments, ItemRules?, int) key = (item.ItemId, item.Enchantments, rules, GameText.Current.Version);
        if (_key == key)
        {
            return;
        }

        _key = key;
        ItemEnchantments lines = item.Enchantments;
        EnchantmentCatalog catalog = rules.Enchantments;
        for (int i = 0; i < ItemEnchantments.MaxLines; i++)
        {
            this.Names[i] = string.Empty;
            this.Effects[i] = string.Empty;
            if (i < lines.Count && catalog.TryGet(lines[i].EnchantId, out EnchantDefinition def))
            {
                this.Names[i] = EnchantLineText.Name(def, lines[i].Rank);
                this.Effects[i] = EnchantLineText.Effect(rules, item.ItemId, def, lines[i].Rank);
            }
        }

        int tier = rules.GetItemTier(item.ItemId);
        int cap = catalog.GetMaxLines(tier);
        this.Head = GameText.Format("enchanting.tier_lines", new TextArg("tier", tier), new TextArg("count", lines.Count), new TextArg("max", cap));
        this.Budgets[0] = Budget("enchanting.budget.offense", catalog.GetUsedBudget(in lines, EnchantCategory.Offense), catalog.OffenseBudget);
        this.Budgets[1] = Budget("enchanting.budget.defense", catalog.GetUsedBudget(in lines, EnchantCategory.Defense), catalog.DefenseBudget);
        this.Budgets[2] = Budget("enchanting.budget.utility", catalog.GetUsedBudget(in lines, EnchantCategory.Utility), catalog.UtilityBudget);
        int pool = rules.Items.TryGet(item.ItemId, out ItemArchetype? archetype) ? CountPool(catalog, archetype, tier, in lines) : 0;
        this.Pool = lines.Count >= cap ? GameText.Get("enchanting.cap_reached")
            : pool > 0 ? GameText.Format("enchanting.pool", new TextArg("count", pool))
            : GameText.Get("enchanting.pool_empty");
    }

    private static string Budget(string key, float used, float limit) => GameText.Format(
        key,
        new TextArg("used", ((int)MathF.Round(used)).ToString(CultureInfo.InvariantCulture)),
        new TextArg("max", ((int)limit).ToString(CultureInfo.InvariantCulture)));

    private static int CountPool(EnchantmentCatalog catalog, ItemArchetype item, int tier, in ItemEnchantments lines)
    {
        int count = 0;
        foreach (EnchantDefinition def in catalog.All)
        {
            if (def.Weight > 0 && EnchantmentCatalog.FitsItem(def, item, tier) && catalog.CanAdd(def, in lines))
            {
                count++;
            }
        }

        return count;
    }
}
