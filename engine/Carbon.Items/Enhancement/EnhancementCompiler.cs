// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using Carbon.Items.Catalog;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;
using Carbon.Items.Serialization;
using Carbon.Primitives.Validation;

namespace Carbon.Items.Enhancement;

/// <summary>
/// Reads and judges <c>enhancement.json</c> (ADR-024, ADR-170) and builds the <see cref="EnhancementTable"/> of it. Loading
/// fails fast on any inconsistency.
/// </summary>
public static class EnhancementCompiler
{
    /// <summary>Parses, validates and compiles an <c>enhancement.json</c> document.</summary>
    /// <param name="json">Document text.</param>
    /// <param name="items">Item catalog used to resolve material and scroll codes.</param>
    /// <returns>The table.</returns>
    /// <exception cref="InvalidDataException">Thrown when the document is malformed or inconsistent.</exception>
    public static EnhancementTable LoadFromJson(string json, ItemCatalog items)
    {
        ArgumentNullException.ThrowIfNull(json);
        ArgumentNullException.ThrowIfNull(items);
        return Compile(RuleDocumentReader.Read(json, ItemsJsonContext.Default.EnhancementDocument, "enhancement.json"), items);
    }

    /// <summary>Validates and compiles <paramref name="document"/>.</summary>
    /// <param name="document">Parsed document.</param>
    /// <param name="items">Item catalog used to resolve codes.</param>
    /// <returns>The table.</returns>
    /// <exception cref="InvalidDataException">Thrown when the document is inconsistent.</exception>
    public static EnhancementTable Compile(EnhancementDocument document, ItemCatalog items)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(items);

        if (document.MaxLevel < 1 || document.MaxLevel > ItemEnhancementPolicy.MaxUpgradeLevel)
        {
            throw Refuse($"maxLevel must be 1..{ItemEnhancementPolicy.MaxUpgradeLevel}.");
        }

        if (document.DowngradeMinLevel < 1 || document.DestroyMinLevel < document.DowngradeMinLevel)
        {
            throw Refuse("needs 1 <= downgradeMinLevel <= destroyMinLevel.");
        }

        EnhancementAnnounceRules announce = document.Announce;
        if (announce.SuccessMinLevel < 0 || announce.SuccessMinLevel > document.MaxLevel)
        {
            throw Refuse("announce.successMinLevel must be 0..maxLevel.");
        }

        IReadOnlyList<EnhancementLevelDefinition> levels = document.Levels;
        if (levels.Count != document.MaxLevel)
        {
            throw Refuse($"needs exactly one levels[] row per level 0..{document.MaxLevel - 1}.");
        }

        float[] statMultipliers = CompileCurve(document.StatBonusPercentByLevel, "statBonusPercentByLevel", document.MaxLevel);
        float[] durabilityMultipliers = CompileCurve(document.DurabilityBonusPercentByLevel, "durabilityBonusPercentByLevel", document.MaxLevel);

        IReadOnlyList<EnhancementTierDefinition> tiers = document.Tiers;
        if (tiers.Count == 0)
        {
            throw Refuse("needs at least one tiers[] entry.");
        }

        EnhancementStep[][] tierSteps = new EnhancementStep[tiers.Count][];
        for (int t = 0; t < tiers.Count; t++)
        {
            EnhancementTierDefinition tier = tiers[t] ?? throw Refuse($"tiers[{t}] is null.");
            if (tier.Tier != t + 1)
            {
                throw Refuse($"tiers[{t}] must have tier = {t + 1}.");
            }

            if (tier.GoldMultiplier < 1 || (t > 0 && tier.GoldMultiplier < tiers[t - 1].GoldMultiplier))
            {
                throw Refuse($"tier {tier.Tier}: goldMultiplier must be >= 1 and never fall with tier.");
            }

            uint ingot = ResolveTierItem(tier.Ingot, tier.Tier, "ingot", items);
            uint catalyst = ResolveTierItem(tier.Catalyst, tier.Tier, "catalyst", items);
            tierSteps[t] = new EnhancementStep[levels.Count];
            for (int i = 0; i < levels.Count; i++)
            {
                tierSteps[t][i] = CompileLevel(levels[i] ?? throw Refuse($"levels[{i}] is null."), i, document, tier.GoldMultiplier, ingot, catalyst, items);
            }
        }

        IReadOnlyList<EnhancementProtectionDefinition> protectionDefs = document.Protections;
        EnhancementProtection[] protections = new EnhancementProtection[protectionDefs.Count];
        for (int i = 0; i < protections.Length; i++)
        {
            EnhancementProtectionDefinition def = protectionDefs[i] ?? throw Refuse($"protections[{i}] is null.");
            if (!items.TryGetByCode(def.Item, out ItemCatalogEntry? item))
            {
                throw Refuse($"protection '{def.Item}' is not in items.json.");
            }

            if (!def.PreventsDowngrade && !def.PreventsDestroy)
            {
                throw Refuse($"protection '{def.Item}' prevents nothing.");
            }

            for (int j = 0; j < i; j++)
            {
                if (protections[j].ItemId == item.Id)
                {
                    throw Refuse($"lists protection '{def.Item}' twice.");
                }
            }

            protections[i] = new EnhancementProtection(item.Id, def.PreventsDowngrade, def.PreventsDestroy);
        }

        return new EnhancementTable(
            tierSteps,
            protections,
            statMultipliers,
            durabilityMultipliers,
            (byte)document.DowngradeMinLevel,
            (byte)document.DestroyMinLevel,
            announce);
    }

    private static EnhancementStep CompileLevel(
        EnhancementLevelDefinition row,
        int index,
        EnhancementDocument document,
        int goldMultiplier,
        uint ingot,
        uint catalyst,
        ItemCatalog items)
    {
        if (row.From != index)
        {
            throw Refuse($"levels[{index}] must have from = {index}.");
        }

        if (row.Success <= 0 || row.NoChange < 0 || row.Downgrade < 0 || row.Destroy < 0 ||
            row.Success + row.NoChange + row.Downgrade + row.Destroy != EnhancementStep.WeightTotal)
        {
            throw Refuse($"level {index}: weights must be non-negative, success > 0, and sum to {EnhancementStep.WeightTotal}.");
        }

        if (row.Downgrade > 0 && index < document.DowngradeMinLevel)
        {
            throw Refuse($"level {index} is below downgradeMinLevel and must not downgrade.");
        }

        if (row.Destroy > 0 && index < document.DestroyMinLevel)
        {
            throw Refuse($"level {index} is below destroyMinLevel and must not destroy.");
        }

        if (row.Gold < 0 || row.Ingots < 0 || row.Catalysts < 0)
        {
            throw Refuse($"level {index}: gold, ingots and catalysts must not be negative.");
        }

        IReadOnlyList<RecipeItemAmount> mats = row.Materials;
        int shared = mats.Count;
        RecipeIngredient[] materials = new RecipeIngredient[shared + (row.Ingots > 0 ? 1 : 0) + (row.Catalysts > 0 ? 1 : 0)];
        for (int k = 0; k < shared; k++)
        {
            RecipeItemAmount amount = mats[k] ?? throw Refuse($"levels[{index}].materials[{k}] is null.");
            if (!items.TryGetByCode(amount.Item, out ItemCatalogEntry? item) || amount.Qty <= 0)
            {
                throw Refuse($"level {index}: material '{amount.Item}' is unknown or has qty <= 0.");
            }

            for (int j = 0; j < k; j++)
            {
                if (materials[j].ItemId == item.Id)
                {
                    throw Refuse($"level {index} lists material '{amount.Item}' twice.");
                }
            }

            if (item.Id == ingot || item.Id == catalyst)
            {
                throw Refuse($"level {index} lists the tier material '{amount.Item}' as a shared material.");
            }

            materials[k] = new RecipeIngredient(item.Id, amount.Qty);
        }

        int next = shared;
        if (row.Ingots > 0)
        {
            materials[next++] = new RecipeIngredient(ingot, row.Ingots);
        }

        if (row.Catalysts > 0)
        {
            materials[next] = new RecipeIngredient(catalyst, row.Catalysts);
        }

        if (materials.Length == 0)
        {
            throw Refuse($"level {index} spends no materials.");
        }

        return new EnhancementStep((byte)index, row.Success, row.NoChange, row.Downgrade, row.Destroy, row.Gold * goldMultiplier, materials);
    }

    private static float[] CompileCurve(IReadOnlyList<int>? percents, string field, int maxLevel)
    {
        if (percents is null || percents.Count != maxLevel + 1 || percents[0] != 0)
        {
            throw Refuse($"{field} needs {maxLevel + 1} entries (levels 0..{maxLevel}) starting at 0.");
        }

        float[] multipliers = new float[percents.Count];
        for (int i = 0; i < multipliers.Length; i++)
        {
            if (percents[i] < 0 || (i > 0 && percents[i] < percents[i - 1]))
            {
                throw Refuse($"{field} must not be negative or fall with level.");
            }

            multipliers[i] = 1f + (percents[i] / 100f);
        }

        return multipliers;
    }

    private static uint ResolveTierItem(string code, int tier, string field, ItemCatalog items) =>
        items.TryGetByCode(code, out ItemCatalogEntry? item)
            ? item.Id
            : throw Refuse($"tier {tier}: {field} '{code}' is not in items.json.");

    private static InvalidDataException Refuse(string sentence) => new($"enhancement.json {sentence}");
}
