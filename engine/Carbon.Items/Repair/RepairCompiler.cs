// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.IO;
using Carbon.Items.Catalog;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;
using Carbon.Items.Enhancement;
using Carbon.Items.Serialization;
using Carbon.Primitives.Validation;

namespace Carbon.Items.Repair;

/// <summary>
/// Reads and judges <c>repair.json</c> (ADR-028, ADR-170) and builds the <see cref="RepairTable"/> of it. Loading fails
/// fast on any inconsistency.
/// </summary>
public static class RepairCompiler
{
    private const string FileName = "repair.json";

    /// <summary>Parses, validates and compiles a <c>repair.json</c> document.</summary>
    /// <param name="json">Document text.</param>
    /// <param name="items">Item catalog used to resolve item and material codes.</param>
    /// <param name="enhancement">Forge table whose durability bonus sets an enhanced item's max durability.</param>
    /// <returns>The table.</returns>
    /// <exception cref="InvalidDataException">Thrown when the document is malformed or inconsistent.</exception>
    public static RepairTable LoadFromJson(string json, ItemCatalog items, EnhancementTable enhancement)
    {
        ArgumentNullException.ThrowIfNull(json);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(enhancement);
        return Compile(RuleDocumentReader.Read(json, ItemsJsonContext.Default.RepairDocument, FileName), items, enhancement);
    }

    /// <summary>Validates and compiles <paramref name="document"/>.</summary>
    /// <param name="document">Parsed document.</param>
    /// <param name="items">Item catalog used to resolve codes.</param>
    /// <param name="enhancement">Forge table whose durability bonus sets an enhanced item's max durability.</param>
    /// <returns>The table.</returns>
    /// <exception cref="InvalidDataException">Thrown when the document is inconsistent.</exception>
    public static RepairTable Compile(RepairDocument document, ItemCatalog items, EnhancementTable enhancement)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(enhancement);

        if (document.StepPercent is < 1 or > 100 || 100 % document.StepPercent != 0)
        {
            throw Refuse("stepPercent must divide 100.");
        }

        RepairStationTiers stations = JudgeStations(document.Stations);
        DurabilityBands bands = JudgeBands(document.DurabilityWarning);
        SmithFee smith = JudgeFee(document.BlacksmithFee);
        int[] tierPercent = JudgeTierPercent(document.TierPercent);
        StrikeWear wear = JudgeWear(document);
        RepairFamily[] families = new RepairFamily[document.Families.Count];
        Dictionary<uint, RepairableItem> byItem = PlaceItems(document.Families, families, items, stations, tierPercent);
        CheckEveryWearingItemIsPlaced(items, byItem, document.NotRepairable);
        return new RepairTable(
            byItem.ToFrozenDictionary(), families, enhancement, new RepairPrices(document.StepPercent, tierPercent, smith), stations, wear, bands);
    }

    private static RepairStationTiers JudgeStations(RepairStationTiers stations)
    {
        if (stations.Workbench < 1 || stations.ForgeAnvil < stations.Workbench || stations.Blacksmith < stations.ForgeAnvil)
        {
            throw Refuse("needs 1 <= stations.workbench <= stations.forgeAnvil <= stations.blacksmith.");
        }

        return stations.StationReachTiles < 1 || stations.BlacksmithReach <= 0f
            ? throw Refuse("stations.stationReachTiles and stations.blacksmithReach must be positive.")
            : stations;
    }

    private static DurabilityBands JudgeBands(DurabilityWarningDefinition warning) =>
        warning.CriticalPercent < 1 || warning.LowPercent <= warning.CriticalPercent || warning.LowPercent >= 100
            ? throw Refuse("needs 1 <= durabilityWarning.criticalPercent < durabilityWarning.lowPercent < 100.")
            : new DurabilityBands(warning.LowPercent, warning.CriticalPercent);

    private static SmithFee JudgeFee(RepairFeeDefinition fee) =>
        fee.PercentOfBasePrice < 0 || fee.Minimum < 0 || !fee.RarityPercent.IsValid
            ? throw Refuse("blacksmithFee values must not be negative.")
            : new SmithFee(fee.PercentOfBasePrice, fee.Minimum, fee.RarityPercent);

    private static int[] JudgeTierPercent(IReadOnlyList<int> document)
    {
        int[] tierPercent = [.. document];
        foreach (int percent in tierPercent)
        {
            if (percent < 1)
            {
                throw Refuse("tierPercent values must be >= 1.");
            }
        }

        return tierPercent;
    }

    private static StrikeWear JudgeWear(RepairDocument document)
    {
        if (!float.IsFinite(document.ToolCombatStrikeWear) || document.ToolCombatStrikeWear <= 0f)
        {
            throw Refuse("toolCombatStrikeWear must be finite and positive.");
        }

        if (document.WeaponStrikeWearByTier is null)
        {
            return new StrikeWear(document.ToolCombatStrikeWear, [1.5f]);
        }

        if (document.WeaponStrikeWearByTier.Count == 0)
        {
            throw Refuse("weaponStrikeWearByTier must not be empty when specified.");
        }

        float[] byTier = [.. document.WeaponStrikeWearByTier];
        foreach (float value in byTier)
        {
            if (!float.IsFinite(value) || value <= 0f)
            {
                throw Refuse("weaponStrikeWearByTier values must be finite and positive.");
            }
        }

        return new StrikeWear(document.ToolCombatStrikeWear, byTier);
    }

    private static Dictionary<uint, RepairableItem> PlaceItems(
        IReadOnlyList<RepairFamilyDefinition> definitions,
        RepairFamily[] families,
        ItemCatalog items,
        RepairStationTiers stations,
        int[] tierPercent)
    {
        Dictionary<uint, RepairableItem> byItem = [];
        HashSet<string> ids = new(StringComparer.Ordinal);
        for (int f = 0; f < definitions.Count; f++)
        {
            RepairFamilyDefinition def = definitions[f] ?? throw Refuse($"families[{f}] is null.");
            if (string.IsNullOrWhiteSpace(def.Id) || !ids.Add(def.Id))
            {
                throw Refuse($"family id '{def.Id}' is empty or repeated.");
            }

            if (def.StationTier < stations.Workbench || def.StationTier > stations.Blacksmith)
            {
                throw Refuse($"family '{def.Id}' stationTier must be a station's tier.");
            }

            RepairFamily family = new(def.Id, def.StationTier, JudgeMaterials(def, f, items));
            families[f] = family;
            for (int i = 0; i < def.Items.Count; i++)
            {
                string code = def.Items[i] ?? throw Refuse($"families[{f}].items[{i}] is null.");
                if (!items.TryGetByCode(code, out ItemCatalogEntry? item) || item.MaxDurability <= 0f)
                {
                    throw Refuse($"family '{def.Id}' item '{code}' must be a known item with durability.");
                }

                if (item.Tier < 0 || item.Tier >= tierPercent.Length)
                {
                    throw Refuse($"tierPercent has no entry for tier {item.Tier} ('{code}').");
                }

                if (!byItem.TryAdd(item.Id, new RepairableItem(family, item)))
                {
                    throw Refuse($"lists item '{code}' in more than one family.");
                }
            }
        }

        return byItem;
    }

    private static RecipeIngredient[] JudgeMaterials(RepairFamilyDefinition family, int at, ItemCatalog items)
    {
        if (family.Materials.Count == 0)
        {
            throw Refuse($"family '{family.Id}' needs at least one material.");
        }

        RecipeIngredient[] materials = new RecipeIngredient[family.Materials.Count];
        for (int m = 0; m < materials.Length; m++)
        {
            RecipeItemAmount amount = family.Materials[m] ?? throw Refuse($"families[{at}].materials[{m}] is null.");
            if (!items.TryGetByCode(amount.Item, out ItemCatalogEntry? material) || material.MaxDurability > 0f || amount.Qty < 1)
            {
                throw Refuse($"family '{family.Id}' material '{amount.Item}' must be a known item without durability and qty >= 1.");
            }

            materials[m] = new RecipeIngredient(material.Id, amount.Qty);
        }

        return materials;
    }

    // An item that wears is in a family or in notRepairable, never both and never neither.
    private static void CheckEveryWearingItemIsPlaced(ItemCatalog items, Dictionary<uint, RepairableItem> byItem, IReadOnlyList<string> notRepairable)
    {
        HashSet<uint> unrepairable = [];
        for (int i = 0; i < notRepairable.Count; i++)
        {
            string code = notRepairable[i] ?? throw Refuse($"notRepairable[{i}] is null.");
            if (!items.TryGetByCode(code, out ItemCatalogEntry? item) || item.MaxDurability <= 0f)
            {
                throw Refuse($"notRepairable item '{code}' must be a known item with durability.");
            }

            if (byItem.ContainsKey(item.Id) || !unrepairable.Add(item.Id))
            {
                throw Refuse($"lists item '{code}' in notRepairable and elsewhere.");
            }
        }

        foreach (ItemCatalogEntry item in items.All)
        {
            if (item.MaxDurability > 0f && !byItem.ContainsKey(item.Id) && !unrepairable.Contains(item.Id))
            {
                throw Refuse($"has neither a family nor a notRepairable entry for '{item.Code}', which has durability.");
            }
        }
    }

    private static InvalidDataException Refuse(string sentence) => new($"{FileName} {sentence}");
}
