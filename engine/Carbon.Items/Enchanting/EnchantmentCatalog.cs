// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Serialization;
using Carbon.Primitives.Random;
using Carbon.Items.Enchanting.Config;

namespace Carbon.Items.Enchanting;

/// <summary>
/// The validated enchant pool compiled from <c>enchantments.json</c> (ADR-052): line caps, category budgets, scroll grades
/// and rank odds, the gold cost curve and the enchants themselves. Loading fails fast on any inconsistency. Every query is
/// allocation-free so combat and stat hooks can call it on the hot path.
/// </summary>
public sealed class EnchantmentCatalog
{
    /// <summary>The highest rank any enchant may have (rank V).</summary>
    public const int MaxRank = 5;

    /// <summary>The item tiers the cost table covers (1..6; tier 6 is reserved for future gear).</summary>
    public const int TierCount = 6;

    private static readonly string[] s_romanRanks = ["", "I", "II", "III", "IV", "V"];

    private readonly EnchantDefinition?[] _byId = new EnchantDefinition?[256];
    private readonly EnchantDefinition[] _all;
    private readonly Dictionary<uint, ScrollEntry> _scrolls;
    private readonly int[] _rerollWeights;
    private readonly long[] _baseGold;
    private readonly Dictionary<string, string[]> _families;

    private EnchantmentCatalog(
        EnchantLimitsDefinition limits,
        EnchantDefinition[] all,
        Dictionary<uint, ScrollEntry> scrolls,
        uint cleansingScrollId,
        uint rerollScrollId,
        int[] rerollWeights,
        long[] baseGold,
        int growthPercent,
        int maxGrowthMultiplier,
        int serviceGoldPercent,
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
        _baseGold = baseGold;
        this.GrowthPercent = growthPercent;
        this.MaxGrowthMultiplier = maxGrowthMultiplier;
        this.ServiceGoldPercent = serviceGoldPercent;
        _families = families;
    }

    /// <summary>Gets an empty catalog (no enchants, no scrolls): every item is unenchantable and every line is ignored.</summary>
    public static EnchantmentCatalog Empty { get; } = new(
        new EnchantLimitsDefinition { MaxLinesDefault = 0, MaxLinesHighTier = 0, HighTierMinItemTier = 1 },
        [],
        [],
        0U,
        0U,
        [0, 0, 0, 0, 0],
        [0, 0, 0, 0, 0, 0],
        100,
        1,
        0,
        []);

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

    /// <summary>Gets the cost growth per enchant ever applied, in percent.</summary>
    public int GrowthPercent { get; }

    /// <summary>Gets the cap of the cost growth factor.</summary>
    public int MaxGrowthMultiplier { get; }

    /// <summary>Gets the gold of a cleanse or reroll, in percent of the item's current grown enchant cost.</summary>
    public int ServiceGoldPercent { get; }

    /// <summary>Gets every enchant, in file order.</summary>
    public ReadOnlySpan<EnchantDefinition> All => _all;

    /// <summary>Gets the roman numeral of <paramref name="rank"/> (<c>I..V</c>; empty outside).</summary>
    /// <param name="rank">Rank.</param>
    /// <returns>The numeral.</returns>
    public static string RomanRank(byte rank) => rank <= MaxRank ? s_romanRanks[rank] : string.Empty;

    /// <summary>Parses, validates and compiles an <c>enchantments.json</c> document.</summary>
    /// <param name="json">Document text.</param>
    /// <param name="items">Item catalog the scroll codes resolve against.</param>
    /// <returns>The catalog.</returns>
    /// <exception cref="InvalidDataException">Thrown when the document is malformed or inconsistent.</exception>
    public static EnchantmentCatalog LoadFromJson(string json, ItemCatalog items)
    {
        ArgumentNullException.ThrowIfNull(json);
        EnchantmentDocument? document;
        try
        {
            document = JsonSerializer.Deserialize(json, ItemsJsonContext.Default.EnchantmentDocument);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"enchantments.json is malformed: {ex.Message}", ex);
        }

        return Compile(document ?? throw new InvalidDataException("enchantments.json is empty."), items);
    }

    /// <summary>Validates and compiles <paramref name="document"/>.</summary>
    /// <param name="document">Parsed document.</param>
    /// <param name="items">Item catalog.</param>
    /// <returns>The catalog.</returns>
    /// <exception cref="InvalidDataException">Thrown when the document is inconsistent.</exception>
    public static EnchantmentCatalog Compile(EnchantmentDocument document, ItemCatalog items)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(items);
        EnchantLimitsDefinition limits = document.Limits ?? throw Fail("limits is missing.");
        if (limits.MaxLinesDefault < 1 || limits.MaxLinesHighTier < limits.MaxLinesDefault || limits.MaxLinesHighTier > ItemEnchantments.MaxLines)
        {
            throw Fail($"limits need 1 <= maxLinesDefault <= maxLinesHighTier <= {ItemEnchantments.MaxLines}.");
        }

        if (limits.HighTierMinItemTier < 1 ||
            !(limits.OffenseBudgetPercent > 0f) || !(limits.DefenseBudgetPercent > 0f) || !(limits.UtilityBudgetPercent > 0f))
        {
            throw Fail("limits need highTierMinItemTier >= 1 and positive budgets.");
        }

        Dictionary<string, string[]> families = new(StringComparer.Ordinal);
        foreach (EnchantFamilyDefinition family in document.Families ?? [])
        {
            if (!IsLowerSnake(family.Id) || family.Monsters is null || family.Monsters.Count == 0 || !families.TryAdd(family.Id, [.. family.Monsters]))
            {
                throw Fail($"family '{family.Id}' needs a unique lower_snake id and at least one monster.");
            }
        }

        Dictionary<uint, ScrollEntry> scrolls = [];
        foreach (EnchantScrollDefinition scroll in document.Ranks ?? [])
        {
            uint scrollId = ResolveItem(items, scroll.Scroll, "ranks[].scroll");
            if (scroll.Grade == ScrollGrade.None || scroll.MaxItemTier < 0)
            {
                throw Fail($"scroll '{scroll.Scroll}' needs a grade and maxItemTier >= 0.");
            }

            int[] weights = CompileWeights(scroll.Weights, $"scroll '{scroll.Scroll}'");
            if (scroll.Grade != ScrollGrade.Ancient && weights[MaxRank - 1] != 0)
            {
                throw Fail($"scroll '{scroll.Scroll}': rank V comes only from an ancient scroll.");
            }

            if (!scrolls.TryAdd(scrollId, new ScrollEntry(scroll.Grade, scroll.MaxItemTier, weights)))
            {
                throw Fail($"scroll '{scroll.Scroll}' is listed twice.");
            }
        }

        if (scrolls.Count == 0)
        {
            throw Fail("ranks needs at least one scroll.");
        }

        EnchantServiceScrollsDefinition services = document.Services ?? throw Fail("services is missing.");
        uint cleansing = ResolveItem(items, services.CleansingScroll, "services.cleansingScroll");
        uint reroll = ResolveItem(items, services.RerollScroll, "services.rerollScroll");
        int[] rerollWeights = CompileWeights(services.RerollWeights, "services.rerollWeights");
        if (rerollWeights[MaxRank - 1] != 0)
        {
            throw Fail("services.rerollWeights: rank V comes only from an ancient scroll.");
        }

        if (scrolls.ContainsKey(cleansing) || scrolls.ContainsKey(reroll) || cleansing == reroll)
        {
            throw Fail("the cleansing, reroll and enchanting scrolls must be different items.");
        }

        EnchantCostDefinition cost = document.Cost ?? throw Fail("cost is missing.");
        if (cost.BaseGoldByTier is null || cost.BaseGoldByTier.Count != TierCount || cost.GrowthPercent < 100 ||
            cost.MaxGrowthMultiplier < 1 || cost.ServiceGoldPercent < 0)
        {
            throw Fail($"cost needs {TierCount} baseGoldByTier values, growthPercent >= 100, maxGrowthMultiplier >= 1 and serviceGoldPercent >= 0.");
        }

        long[] baseGold = new long[TierCount];
        for (int i = 0; i < TierCount; i++)
        {
            baseGold[i] = cost.BaseGoldByTier[i];
            if (baseGold[i] <= 0 || (i > 0 && baseGold[i] < baseGold[i - 1]))
            {
                throw Fail("cost.baseGoldByTier must be positive and never fall with tier.");
            }
        }

        IReadOnlyList<EnchantEntryDefinition> entries = document.Enchants ?? [];
        EnchantDefinition[] all = new EnchantDefinition[entries.Count];
        Dictionary<string, byte> idsByCode = new(StringComparer.Ordinal);
        HashSet<int> numericIds = [];
        for (int i = 0; i < entries.Count; i++)
        {
            EnchantEntryDefinition entry = entries[i];
            all[i] = CompileEnchant(entry, families);
            if (!idsByCode.TryAdd(entry.Id, all[i].Id) || !numericIds.Add(entry.NumericId))
            {
                throw Fail($"enchant '{entry.Id}' (numericId {entry.NumericId}) is listed twice.");
            }
        }

        for (int i = 0; i < entries.Count; i++)
        {
            IReadOnlyList<string> conflicts = entries[i].IncompatibleWith ?? [];
            for (int c = 0; c < conflicts.Count; c++)
            {
                if (!idsByCode.TryGetValue(conflicts[c], out byte otherId) || otherId == all[i].Id)
                {
                    throw Fail($"enchant '{entries[i].Id}' incompatibleWith names unknown or self '{conflicts[c]}'.");
                }

                all[i].SetIncompatible(c, otherId);
            }
        }

        // Incompatibility must be symmetric, or the roll order would decide which pair is allowed.
        foreach (EnchantDefinition def in all)
        {
            foreach (EnchantDefinition other in all)
            {
                if (def.IsIncompatibleWith(other.Id) != other.IsIncompatibleWith(def.Id))
                {
                    throw Fail($"incompatibleWith between '{def.Code}' and '{other.Code}' must be listed on both.");
                }
            }
        }

        return new EnchantmentCatalog(limits, all, scrolls, cleansing, reroll, rerollWeights, baseGold, cost.GrowthPercent, cost.MaxGrowthMultiplier, cost.ServiceGoldPercent, families);
    }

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

    /// <summary>
    /// Gets the gold an enchant on an item of <paramref name="itemTier"/> costs after <paramref name="appliedCount"/>
    /// earlier enchants: <c>base(tier) × (growth%)^count</c>, the factor capped at <see cref="MaxGrowthMultiplier"/>.
    /// </summary>
    /// <param name="itemTier">Item tier (clamped to 1..6).</param>
    /// <param name="appliedCount">Enchants ever applied to the item.</param>
    /// <returns>Gold.</returns>
    public long GetEnchantGold(int itemTier, int appliedCount)
    {
        long baseGold = _baseGold[Math.Clamp(itemTier, 1, TierCount) - 1];
        double growth = Math.Min(Math.Pow(this.GrowthPercent / 100.0, Math.Max(0, appliedCount)), this.MaxGrowthMultiplier);
        return (long)Math.Round(baseGold * growth, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// Gets the gold of a cleanse or reroll on an item of <paramref name="itemTier"/> after <paramref name="appliedCount"/>
    /// enchants: <see cref="ServiceGoldPercent"/> of the CURRENT grown enchant cost, so cleanse-and-retry loops stay dear.
    /// </summary>
    /// <param name="itemTier">Item tier.</param>
    /// <param name="appliedCount">Enchants ever applied to the item.</param>
    /// <returns>Gold.</returns>
    public long GetServiceGold(int itemTier, int appliedCount) =>
        this.GetEnchantGold(itemTier, appliedCount) * this.ServiceGoldPercent / 100L;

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

    /// <summary>
    /// Picks one enchant for <paramref name="item"/> from the weighted pool of enchants that fit it and can still be
    /// added, then rolls its rank on <paramref name="rankWeights"/> and lowers it to the enchant's max rank and to the
    /// highest rank that still fits the category budget. Allocation-free.
    /// </summary>
    /// <param name="item">Item archetype.</param>
    /// <param name="itemTier">Item tier.</param>
    /// <param name="lines">Current lines.</param>
    /// <param name="rankWeights">Rank weights I..V of the scroll.</param>
    /// <param name="random">Server roll stream.</param>
    /// <param name="line">The rolled line.</param>
    /// <returns><see langword="false"/> when the pool is empty (nothing rolled, the stream is untouched).</returns>
    public bool TryRollLine(ItemArchetype item, int itemTier, in ItemEnchantments lines, ReadOnlySpan<int> rankWeights, ref DeterministicRandom random, out EnchantLine line)
    {
        ArgumentNullException.ThrowIfNull(item);
        line = default;
        int total = this.PoolWeight(item, itemTier, in lines);
        if (total <= 0)
        {
            return false;
        }

        int pick = random.NextInt(0, total);
        EnchantDefinition? chosen = null;
        foreach (EnchantDefinition def in _all)
        {
            if (def.Weight > 0 && FitsItem(def, item, itemTier) && this.CanAdd(def, in lines))
            {
                if (pick < def.Weight)
                {
                    chosen = def;
                    break;
                }

                pick -= def.Weight;
            }
        }

        if (chosen is null)
        {
            return false;
        }

        float room = this.GetBudget(chosen.Category) - this.GetUsedBudget(in lines, chosen.Category);
        line = new EnchantLine(chosen.Id, RollRank(chosen, rankWeights, room, ref random));
        return true;
    }

    /// <summary>Gets the total roll weight of the enchants that could be added to the item (0 = refused).</summary>
    /// <param name="item">Item archetype.</param>
    /// <param name="itemTier">Item tier.</param>
    /// <param name="lines">Current lines.</param>
    /// <returns>The pool weight.</returns>
    public int PoolWeight(ItemArchetype item, int itemTier, in ItemEnchantments lines)
    {
        ArgumentNullException.ThrowIfNull(item);
        int total = 0;
        foreach (EnchantDefinition def in _all)
        {
            if (def.Weight > 0 && FitsItem(def, item, itemTier) && this.CanAdd(def, in lines))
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
            int pick = random.NextInt(0, total);
            for (int i = 0; i < rankWeights.Length; i++)
            {
                if (pick < rankWeights[i])
                {
                    rank = (byte)(i + 1);
                    break;
                }

                pick -= rankWeights[i];
            }
        }

        rank = Math.Min(rank, def.MaxRank);
        while (rank > 1 && def.BudgetAt(rank) > budgetRoom + 1e-4f)
        {
            rank--;
        }

        return rank;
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

    private static EnchantDefinition CompileEnchant(EnchantEntryDefinition entry, Dictionary<string, string[]> families)
    {
        if (!IsLowerSnake(entry.Id))
        {
            throw Fail($"enchant id '{entry.Id}' must be lower_snake.");
        }

        if (entry.NumericId is < 1 or > 255)
        {
            throw Fail($"enchant '{entry.Id}' numericId must be 1..255.");
        }

        if (entry.Effect == EnchantEffect.None || !Enum.IsDefined(entry.Category))
        {
            throw Fail($"enchant '{entry.Id}' needs an effect and a category.");
        }

        if (entry.Values is null || entry.Values.Count is < 1 or > MaxRank || entry.MaxRank != entry.Values.Count)
        {
            throw Fail($"enchant '{entry.Id}' needs maxRank 1..{MaxRank} and exactly one value per rank.");
        }

        float[] values = new float[entry.Values.Count];
        for (int r = 0; r < values.Length; r++)
        {
            values[r] = entry.Values[r];
            if (!(values[r] > 0f) || !float.IsFinite(values[r]) || (r > 0 && values[r] <= values[r - 1]))
            {
                throw Fail($"enchant '{entry.Id}' values must be positive and rise with rank.");
            }
        }

        if (!(entry.BudgetScale > 0f) || !float.IsFinite(entry.BudgetScale) || entry.Weight < 0 || entry.MinItemTier is < 1 or > TierCount)
        {
            throw Fail($"enchant '{entry.Id}' needs budgetScale > 0, weight >= 0 and minItemTier 1..{TierCount}.");
        }

        EnchantTargets targets = EnchantTargets.None;
        foreach (string kind in entry.AppliesTo ?? [])
        {
            targets |= kind switch
            {
                "weapon" => EnchantTargets.Weapon,
                "armor" => EnchantTargets.Armor,
                "accessory" => EnchantTargets.Accessory,
                "tool" => EnchantTargets.Tool,
                "any" => EnchantTargets.Any,
                _ => throw Fail($"enchant '{entry.Id}' appliesTo '{kind}' is not weapon/armor/accessory/tool/any."),
            };
        }

        if (targets == EnchantTargets.None)
        {
            throw Fail($"enchant '{entry.Id}' needs appliesTo.");
        }

        string? requiredFamily = GetBaneFamily(entry.Effect);
        if (!string.Equals(requiredFamily, entry.Family, StringComparison.Ordinal) ||
            (requiredFamily is not null && !families.ContainsKey(requiredFamily)))
        {
            throw Fail($"enchant '{entry.Id}' family must be '{requiredFamily ?? "null"}' and listed in families.");
        }

        EquipmentSlotKind[] slots = [.. entry.Slots ?? []];
        return new EnchantDefinition(
            (byte)entry.NumericId,
            entry.Id,
            entry.Category,
            targets,
            slots,
            entry.RangedOnly,
            entry.Effect,
            values,
            entry.BudgetScale,
            entry.Weight,
            entry.MinItemTier,
            new byte[(entry.IncompatibleWith ?? []).Count]);
    }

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

    private static int[] CompileWeights(IReadOnlyList<int>? weights, string owner)
    {
        if (weights is null || weights.Count != MaxRank)
        {
            throw Fail($"{owner} needs {MaxRank} rank weights (I..V).");
        }

        int[] result = new int[MaxRank];
        int total = 0;
        for (int i = 0; i < MaxRank; i++)
        {
            result[i] = weights[i];
            if (result[i] < 0)
            {
                throw Fail($"{owner} rank weights must not be negative.");
            }

            total += result[i];
        }

        return total > 0 ? result : throw Fail($"{owner} rank weights must not all be zero.");
    }

    private static uint ResolveItem(ItemCatalog items, string code, string field) =>
        !string.IsNullOrEmpty(code) && items.TryGetByCode(code, out ItemCatalogEntry? entry) && entry is not null
            ? entry.Id
            : throw Fail($"{field} '{code}' is not in items.json.");

    private static bool IsLowerSnake(string? value)
    {
        if (string.IsNullOrEmpty(value) || value[0] is < 'a' or > 'z')
        {
            return false;
        }

        foreach (char c in value)
        {
            if (c is not ((>= 'a' and <= 'z') or (>= '0' and <= '9') or '_'))
            {
                return false;
            }
        }

        return true;
    }

    private static InvalidDataException Fail(string message) => new($"enchantments.json: {message}");

    private readonly record struct ScrollEntry(ScrollGrade Grade, int MaxItemTier, int[] Weights);
}
