// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting.Config;
using Carbon.Items.Serialization;

namespace Carbon.Items.Enchanting;

/// <summary>
/// Reads and checks <c>enchantments.json</c> (ADR-052) and builds the <see cref="EnchantmentCatalog"/> of it. Loading
/// fails fast on any inconsistency.
/// </summary>
public static class EnchantmentCompiler
{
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
            if (scroll.Grade != ScrollGrade.Ancient && weights[EnchantmentCatalog.MaxRank - 1] != 0)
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
        if (rerollWeights[EnchantmentCatalog.MaxRank - 1] != 0)
        {
            throw Fail("services.rerollWeights: rank V comes only from an ancient scroll.");
        }

        if (scrolls.ContainsKey(cleansing) || scrolls.ContainsKey(reroll) || cleansing == reroll)
        {
            throw Fail("the cleansing, reroll and enchanting scrolls must be different items.");
        }

        EnchantCostDefinition cost = document.Cost ?? throw Fail("cost is missing.");
        if (cost.BaseGoldByTier is null || cost.BaseGoldByTier.Count != EnchantmentCatalog.TierCount || cost.GrowthPercent < 100 ||
            cost.MaxGrowthMultiplier < 1 || cost.ServiceGoldPercent < 0)
        {
            throw Fail($"cost needs {EnchantmentCatalog.TierCount} baseGoldByTier values, growthPercent >= 100, maxGrowthMultiplier >= 1 and serviceGoldPercent >= 0.");
        }

        long[] baseGold = new long[EnchantmentCatalog.TierCount];
        for (int i = 0; i < EnchantmentCatalog.TierCount; i++)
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

        EnchantCost prices = new(baseGold, cost.GrowthPercent, cost.MaxGrowthMultiplier, cost.ServiceGoldPercent);
        return new EnchantmentCatalog(limits, all, scrolls, cleansing, reroll, rerollWeights, prices, families);
    }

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

        if (entry.Values is null || entry.Values.Count is < 1 or > EnchantmentCatalog.MaxRank || entry.MaxRank != entry.Values.Count)
        {
            throw Fail($"enchant '{entry.Id}' needs maxRank 1..{EnchantmentCatalog.MaxRank} and exactly one value per rank.");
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

        if (!(entry.BudgetScale > 0f) || !float.IsFinite(entry.BudgetScale) || entry.Weight < 0 || entry.MinItemTier is < 1 or > EnchantmentCatalog.TierCount)
        {
            throw Fail($"enchant '{entry.Id}' needs budgetScale > 0, weight >= 0 and minItemTier 1..{EnchantmentCatalog.TierCount}.");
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

        string? requiredFamily = EnchantmentCatalog.GetBaneFamily(entry.Effect);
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

    private static int[] CompileWeights(IReadOnlyList<int>? weights, string owner)
    {
        if (weights is null || weights.Count != EnchantmentCatalog.MaxRank)
        {
            throw Fail($"{owner} needs {EnchantmentCatalog.MaxRank} rank weights (I..V).");
        }

        int[] result = new int[EnchantmentCatalog.MaxRank];
        int total = 0;
        for (int i = 0; i < EnchantmentCatalog.MaxRank; i++)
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
}
