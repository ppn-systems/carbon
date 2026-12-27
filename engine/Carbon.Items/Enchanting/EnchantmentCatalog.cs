// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Items.Inventory;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting.Config;

namespace Carbon.Items.Enchanting;

/// <summary>
/// The enchantments of the game, as <see cref="EnchantmentCompiler"/> read them (ADR-052): line caps, category budgets,
/// scroll grades and rank odds, and what each enchantment does and fits. <see cref="EnchantPool"/> draws from it and
/// <see cref="Cost"/> prices it. Every query is allocation-free so combat and stat hooks can call it on the hot path.
/// </summary>
public sealed class EnchantmentCatalog
{
    /// <summary>The highest rank any enchant may have (rank V).</summary>
    public const int MaxRank = 5;

    /// <summary>The item tiers the cost table covers (1..6; tier 6 is reserved for future gear).</summary>
    public const int TierCount = 6;

    private readonly EnchantDefinition?[] _byId = new EnchantDefinition?[256];
    private readonly EnchantDefinition[] _all;
    private readonly Dictionary<uint, ScrollEntry> _scrolls;
    private readonly int[] _rerollWeights;
    private readonly Dictionary<string, string[]> _families;

    internal EnchantmentCatalog(
        EnchantLimitsDefinition limits,
        EnchantDefinition[] all,
        Dictionary<uint, ScrollEntry> scrolls,
        uint cleansingScrollId,
        uint rerollScrollId,
        int[] rerollWeights,
        EnchantCost cost,
        Dictionary<string, string[]> families)
    {
        this.MaxLinesDefault = limits.MaxLinesDefault;
        this.MaxLinesHighTier = limits.MaxLinesHighTier;
        this.HighTierMinItemTier = limits.HighTierMinItemTier;
        this.OffenseBudget = limits.OffenseBudgetPercent;
        this.DefenseBudget = limits.DefenseBudgetPercent;
        this.UtilityBudget = limits.UtilityBudgetPercent;
        _all = all;
        foreach (EnchantDefinition def in all)
        {
            _byId[def.Id] = def;
        }

        _scrolls = scrolls;
        this.CleansingScrollId = cleansingScrollId;
        this.RerollScrollId = rerollScrollId;
        _rerollWeights = rerollWeights;
        this.Cost = cost;
        _families = families;
    }

    /// <summary>Gets the line cap of items below <see cref="HighTierMinItemTier"/>.</summary>
    public int MaxLinesDefault { get; }

    /// <summary>Gets the line cap of items from <see cref="HighTierMinItemTier"/> up.</summary>
    public int MaxLinesHighTier { get; }

    /// <summary>Gets the first item tier that gets <see cref="MaxLinesHighTier"/>.</summary>
    public int HighTierMinItemTier { get; }

    /// <summary>Gets the per-item offense budget (percent points).</summary>
    public float OffenseBudget { get; }

    /// <summary>Gets the per-item defense budget (percent points).</summary>
    public float DefenseBudget { get; }

    /// <summary>Gets the per-item utility budget (percent points).</summary>
    public float UtilityBudget { get; }

    /// <summary>Gets the Cleansing Scroll item id (<c>0</c> when none).</summary>
    public uint CleansingScrollId { get; }

    /// <summary>Gets the Reroll Scroll item id (<c>0</c> when none).</summary>
    public uint RerollScrollId { get; }

    /// <summary>Gets what enchanting, cleansing and rerolling cost in gold.</summary>
    public EnchantCost Cost { get; }

    /// <summary>Gets every enchant, in file order.</summary>
    public ReadOnlySpan<EnchantDefinition> All => _all;

    /// <summary>Gets the enchant with numeric <paramref name="id"/>.</summary>
    /// <param name="id">Numeric id.</param>
    /// <param name="definition">The enchant.</param>
    /// <returns><see langword="true"/> when known.</returns>
    public bool TryGet(byte id, out EnchantDefinition definition)
    {
        definition = _byId[id]!;
        return definition is not null;
    }

    /// <summary>Gets the monsters of a family (<c>beast</c>, <c>undead</c>, <c>elemental</c>), or empty.</summary>
    /// <param name="family">Family id.</param>
    /// <returns>The <c>monsters.json</c> ids.</returns>
    public IReadOnlyList<string> GetFamilyMonsters(string family) =>
        _families.TryGetValue(family, out string[]? monsters) ? monsters : [];

    /// <summary>Gets the grade of Enchanting Scroll <paramref name="itemId"/>.</summary>
    /// <param name="itemId">Item id.</param>
    /// <returns>The grade, or <see cref="ScrollGrade.None"/> when it is not an Enchanting Scroll.</returns>
    public ScrollGrade GetScrollGrade(uint itemId) =>
        _scrolls.TryGetValue(itemId, out ScrollEntry entry) ? entry.Grade : ScrollGrade.None;

    /// <summary>Gets the Enchanting Scroll item of <paramref name="grade"/>.</summary>
    /// <param name="grade">Scroll grade.</param>
    /// <returns>The item id, or <c>0</c> when no scroll has that grade.</returns>
    public uint GetScrollItemId(ScrollGrade grade)
    {
        foreach (KeyValuePair<uint, ScrollEntry> scroll in _scrolls)
        {
            if (scroll.Value.Grade == grade)
            {
                return scroll.Key;
            }
        }

        return 0U;
    }

    /// <summary>Gets whether Enchanting Scroll <paramref name="scrollItemId"/> works on an item of <paramref name="itemTier"/>.</summary>
    /// <param name="scrollItemId">Scroll item id.</param>
    /// <param name="itemTier">Item tier.</param>
    /// <returns><see langword="true"/> when the scroll reaches the tier.</returns>
    public bool ScrollReachesTier(uint scrollItemId, int itemTier) =>
        _scrolls.TryGetValue(scrollItemId, out ScrollEntry entry) && (entry.MaxItemTier == 0 || itemTier <= entry.MaxItemTier);

    /// <summary>Gets the highest item tier Enchanting Scroll <paramref name="scrollItemId"/> works on.</summary>
    /// <param name="scrollItemId">Scroll item id.</param>
    /// <returns>The tier, or <c>0</c> when the scroll reaches every tier or is not an Enchanting Scroll.</returns>
    public int GetMaxItemTier(uint scrollItemId) => _scrolls.TryGetValue(scrollItemId, out ScrollEntry entry) ? entry.MaxItemTier : 0;

    /// <summary>Gets the rank weights (I..V) of Enchanting Scroll <paramref name="scrollItemId"/>.</summary>
    /// <param name="scrollItemId">Scroll item id.</param>
    /// <returns>The weights, or empty for an unknown scroll.</returns>
    public ReadOnlySpan<int> GetRankWeights(uint scrollItemId) =>
        _scrolls.TryGetValue(scrollItemId, out ScrollEntry entry) ? entry.Weights : [];

    /// <summary>Gets the rank weights (I..V) of a Reroll Scroll.</summary>
    public ReadOnlySpan<int> RerollWeights => _rerollWeights;

    /// <summary>Gets the line cap of an item of <paramref name="itemTier"/>.</summary>
    /// <param name="itemTier">Item tier.</param>
    /// <returns>3 by default, 4 from the high tier up (data-driven).</returns>
    public int GetMaxLines(int itemTier) => itemTier >= this.HighTierMinItemTier ? this.MaxLinesHighTier : this.MaxLinesDefault;

    /// <summary>Gets the per-item budget of <paramref name="category"/>.</summary>
    /// <param name="category">Category.</param>
    /// <returns>Budget points.</returns>
    public float GetBudget(EnchantCategory category) => category switch
    {
        EnchantCategory.Offense => this.OffenseBudget,
        EnchantCategory.Defense => this.DefenseBudget,
        EnchantCategory.Utility => this.UtilityBudget,
        _ => this.UtilityBudget,
    };

    /// <summary>
    /// Gets the aura of <paramref name="lines"/>: its line count and dominant category (the category with the most
    /// lines; a tie between categories is <see cref="EnchantAuraKind.Mixed"/>). Unknown enchant ids are skipped.
    /// </summary>
    /// <param name="lines">Item lines.</param>
    /// <returns>The glow (<see cref="EnchantGlow.None"/> without lines).</returns>
    public EnchantGlow GetGlow(in ItemEnchantments lines)
    {
        int offense = 0;
        int defense = 0;
        int utility = 0;
        int count = lines.Count;
        for (int i = 0; i < count; i++)
        {
            if (!this.TryGet(lines[i].EnchantId, out EnchantDefinition def))
            {
                continue;
            }

            switch (def.Category)
            {
                case EnchantCategory.Offense:
                    offense++;
                    break;
                case EnchantCategory.Defense:
                    defense++;
                    break;
                case EnchantCategory.Utility:
                default:
                    utility++;
                    break;
            }
        }

        int top = Math.Max(offense, Math.Max(defense, utility));
        if (top == 0)
        {
            return EnchantGlow.None;
        }

        int leaders = (offense == top ? 1 : 0) + (defense == top ? 1 : 0) + (utility == top ? 1 : 0);
        EnchantAuraKind kind = leaders > 1 ? EnchantAuraKind.Mixed
            : offense == top ? EnchantAuraKind.Offense
            : defense == top ? EnchantAuraKind.Defense
            : EnchantAuraKind.Utility;
        return new EnchantGlow((byte)count, kind);
    }

    /// <summary>Gets the budget of <paramref name="category"/> the lines of <paramref name="lines"/> already use.</summary>
    /// <param name="lines">Item lines.</param>
    /// <param name="category">Category.</param>
    /// <param name="skipIndex">A line to leave out (a reroll), or <c>-1</c>.</param>
    /// <returns>Budget points used.</returns>
    public float GetUsedBudget(in ItemEnchantments lines, EnchantCategory category, int skipIndex = -1)
    {
        float used = 0f;
        int count = lines.Count;
        for (int i = 0; i < count; i++)
        {
            EnchantLine line = lines[i];
            if (i != skipIndex && this.TryGet(line.EnchantId, out EnchantDefinition def) && def.Category == category)
            {
                used += def.BudgetAt(line.Rank);
            }
        }

        return used;
    }

    /// <summary>Gets which kind of enchantable item <paramref name="item"/> is.</summary>
    /// <param name="item">Item archetype.</param>
    /// <returns>The single kind flag, or <see cref="EnchantTargets.None"/> when it cannot be enchanted.</returns>
    public static EnchantTargets GetTargetKind(ItemArchetype item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item.MaxStackSize > 1 || item.EquipSlot == EquipmentSlotKind.None)
        {
            return EnchantTargets.None;
        }

        return item.Category switch
        {
            ItemCategory.Weapon => EnchantTargets.Weapon,
            ItemCategory.Tool => EnchantTargets.Tool,
            ItemCategory.Armor => EnchantTargets.Armor,
            ItemCategory.Accessory => EnchantTargets.Accessory,
            ItemCategory.None or ItemCategory.Resource or ItemCategory.Consumable or ItemCategory.Placeable or ItemCategory.Quest => EnchantTargets.None,
            _ => EnchantTargets.None,
        };
    }

    /// <summary>Gets whether <paramref name="def"/> may roll on <paramref name="item"/> of <paramref name="itemTier"/>, ignoring the lines it already has.</summary>
    /// <param name="def">Enchant.</param>
    /// <param name="item">Item archetype.</param>
    /// <param name="itemTier">Item tier.</param>
    /// <returns><see langword="true"/> when it fits the item kind, slot, ranged filter and tier, and its effect can work there.</returns>
    public static bool FitsItem(EnchantDefinition def, ItemArchetype item, int itemTier)
    {
        ArgumentNullException.ThrowIfNull(def);
        EnchantTargets kind = GetTargetKind(item);
        if (kind == EnchantTargets.None || (def.AppliesTo & kind) == 0 || itemTier < def.MinItemTier)
        {
            return false;
        }

        if (def.RangedOnly && !(item.ProjectileSpeed > 0f))
        {
            return false;
        }

        // Nothing wears on an item without durability, so there is no loss to slow and nothing to repair.
        if (def.Effect is EnchantEffect.DurabilityLossPercent or EnchantEffect.SelfRepairPerMinute && !(item.MaxDurability > 0f))
        {
            return false;
        }

        ReadOnlySpan<EquipmentSlotKind> slots = def.Slots.Span;
        return slots.IsEmpty || slots.IndexOf(item.EquipSlot) >= 0;
    }

    /// <summary>
    /// Gets whether <paramref name="def"/> can be added at rank I to an item holding <paramref name="lines"/>: not already
    /// on it, compatible with every line, and its rank I fits the remaining category budget.
    /// </summary>
    /// <param name="def">Enchant.</param>
    /// <param name="lines">Item lines.</param>
    /// <returns><see langword="true"/> when it can be added.</returns>
    public bool CanAdd(EnchantDefinition def, in ItemEnchantments lines)
    {
        ArgumentNullException.ThrowIfNull(def);
        int count = lines.Count;
        for (int i = 0; i < count; i++)
        {
            byte other = lines[i].EnchantId;
            if (other == def.Id || def.IsIncompatibleWith(other))
            {
                return false;
            }
        }

        return this.GetUsedBudget(in lines, def.Category) + def.BudgetAt(1) <= this.GetBudget(def.Category) + 1e-4f;
    }

    /// <summary>Sums the value of every line of <paramref name="lines"/> that feeds <paramref name="effect"/>.</summary>
    /// <param name="lines">Item lines.</param>
    /// <param name="effect">Effect.</param>
    /// <returns>The summed value (0 when none).</returns>
    public float SumEffect(in ItemEnchantments lines, EnchantEffect effect)
    {
        float sum = 0f;
        int count = lines.Count;
        for (int i = 0; i < count; i++)
        {
            EnchantLine line = lines[i];
            if (this.TryGet(line.EnchantId, out EnchantDefinition def) && def.Effect == effect)
            {
                sum += def.ValueAt(line.Rank);
            }
        }

        return sum;
    }

    /// <summary>Sums the value of every line of the item in <paramref name="slot"/> that feeds <paramref name="effect"/>.</summary>
    /// <param name="slot">Item slot.</param>
    /// <param name="effect">Effect.</param>
    /// <returns>The summed value.</returns>
    public float SumEffect(in ItemSlot slot, EnchantEffect effect) =>
        slot.Enchantments.PackedLines == 0UL ? 0f : this.SumEffect(slot.Enchantments, effect);

    /// <summary>Gets the monster family a bane effect targets (<c>beast</c>, <c>undead</c>, <c>elemental</c>), or <see langword="null"/>.</summary>
    /// <param name="effect">Effect.</param>
    /// <returns>The family id.</returns>
    public static string? GetBaneFamily(EnchantEffect effect)
    {
        if (effect == EnchantEffect.BeastBanePercent)
        {
            return "beast";
        }

        if (effect == EnchantEffect.UndeadBanePercent)
        {
            return "undead";
        }

        return effect == EnchantEffect.ElementalBanePercent ? "elemental" : null;
    }
}
