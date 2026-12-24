// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Text.Json;
using Carbon.Contracts.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;
using Carbon.Items.Serialization;
using Carbon.Primitives.Random;

namespace Carbon.Items.Enhancement;

/// <summary>
/// The validated forge enhancement table compiled from <c>enhancement.json</c> (ADR-024): the stat and durability bonus
/// per level, per-level outcome weights, the safe thresholds, the protection scrolls, and one attempt row per item tier
/// and level (gold = level gold x tier multiplier; materials = the level's shared materials plus the tier's ingots and
/// catalysts). Immutable; the server and each synced client hold one per <see cref="ItemRules"/>.
/// </summary>
public sealed class EnhancementTable
{
    /// <summary>The outcome weights of every row sum to this (per mille).</summary>
    public const int WeightTotal = 1000;

    private readonly EnhancementStep[][] _tierSteps;
    private readonly EnhancementProtection[] _protections;
    private readonly float[] _statMultipliers;
    private readonly float[] _durabilityMultipliers;

    private EnhancementTable(
        EnhancementStep[][] tierSteps,
        EnhancementProtection[] protections,
        float[] statMultipliers,
        float[] durabilityMultipliers,
        byte downgradeMinLevel,
        byte destroyMinLevel,
        byte announceSuccessMinLevel,
        bool announceDestroyed)
    {
        _tierSteps = tierSteps;
        _protections = protections;
        _statMultipliers = statMultipliers;
        _durabilityMultipliers = durabilityMultipliers;
        this.DowngradeMinLevel = downgradeMinLevel;
        this.DestroyMinLevel = destroyMinLevel;
        this.AnnounceSuccessMinLevel = announceSuccessMinLevel;
        this.AnnounceDestroyed = announceDestroyed;
    }

    /// <summary>Gets the highest level the forge can reach.</summary>
    public byte MaxLevel => (byte)_tierSteps[0].Length;

    /// <summary>Gets the number of item tiers with their own costs; higher item tiers use the last one.</summary>
    internal int TierCount => _tierSteps.Length;

    /// <summary>Gets the lowest current level from which a failure may drop a level.</summary>
    public byte DowngradeMinLevel { get; }

    /// <summary>Gets the lowest current level from which a failure may destroy the item.</summary>
    public byte DestroyMinLevel { get; }

    /// <summary>Gets the lowest level reached by a success that is announced world-wide (<c>0</c>: never).</summary>
    public byte AnnounceSuccessMinLevel { get; }

    /// <summary>Gets whether a destroyed item is announced world-wide.</summary>
    public bool AnnounceDestroyed { get; }

    /// <summary>Returns whether an attempt with <paramref name="outcome"/> that left the item at <paramref name="newLevel"/> is announced world-wide.</summary>
    /// <param name="outcome">Rolled outcome.</param>
    /// <param name="newLevel">Level after the attempt.</param>
    /// <returns><see langword="true"/> for a success at or above <see cref="AnnounceSuccessMinLevel"/>, or a destroyed item when <see cref="AnnounceDestroyed"/>.</returns>
    public bool IsAnnounced(EnhancementOutcome outcome, byte newLevel) =>
        (outcome == EnhancementOutcome.Success && this.AnnounceSuccessMinLevel > 0 && newLevel >= this.AnnounceSuccessMinLevel)
        || (outcome == EnhancementOutcome.Destroyed && this.AnnounceDestroyed);

    /// <summary>Gets every attempt row of an item of <paramref name="itemTier"/>, indexed by current level.</summary>
    /// <param name="itemTier">Item tier (clamped to <c>1..</c><see cref="TierCount"/>).</param>
    /// <returns>The rows.</returns>
    public ReadOnlySpan<EnhancementStep> GetSteps(int itemTier) => _tierSteps[this.TierIndex(itemTier)];

    /// <summary>Gets every protection scroll.</summary>
    public ReadOnlySpan<EnhancementProtection> Protections => _protections;

    /// <summary>Parses, validates and compiles an <c>enhancement.json</c> document.</summary>
    /// <param name="json">Document text.</param>
    /// <param name="items">Item catalog used to resolve material and scroll codes.</param>
    /// <returns>The compiled table.</returns>
    /// <exception cref="InvalidDataException">Thrown when the document is malformed or inconsistent.</exception>
    public static EnhancementTable LoadFromJson(string json, ItemCatalog items)
    {
        ArgumentNullException.ThrowIfNull(json);
        ArgumentNullException.ThrowIfNull(items);
        EnhancementDocument? document;
        try
        {
            document = JsonSerializer.Deserialize(json, ItemsJsonContext.Default.EnhancementDocument);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"enhancement.json is malformed: {ex.Message}", ex);
        }

        return Compile(document ?? throw new InvalidDataException("enhancement.json is empty."), items);
    }

    /// <summary>Validates and compiles <paramref name="document"/>.</summary>
    /// <param name="document">Parsed document.</param>
    /// <param name="items">Item catalog used to resolve codes.</param>
    /// <returns>The compiled table.</returns>
    /// <exception cref="InvalidDataException">Thrown when the document is inconsistent.</exception>
    public static EnhancementTable Compile(EnhancementDocument document, ItemCatalog items)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(items);

        if (document.MaxLevel < 1 || document.MaxLevel > ItemEnhancementPolicy.MaxUpgradeLevel)
        {
            throw new InvalidDataException($"enhancement.json maxLevel must be 1..{ItemEnhancementPolicy.MaxUpgradeLevel}.");
        }

        if (document.DowngradeMinLevel < 1 || document.DestroyMinLevel < document.DowngradeMinLevel)
        {
            throw new InvalidDataException("enhancement.json needs 1 <= downgradeMinLevel <= destroyMinLevel.");
        }

        EnhancementAnnounceRules announce = document.Announce ?? new EnhancementAnnounceRules();
        if (announce.SuccessMinLevel < 0 || announce.SuccessMinLevel > document.MaxLevel)
        {
            throw new InvalidDataException("enhancement.json announce.successMinLevel must be 0..maxLevel.");
        }

        IReadOnlyList<EnhancementLevelDefinition> levels = document.Levels ?? [];
        if (levels.Count != document.MaxLevel)
        {
            throw new InvalidDataException($"enhancement.json needs exactly one levels[] row per level 0..{document.MaxLevel - 1}.");
        }

        float[] statMultipliers = CompileCurve(document.StatBonusPercentByLevel, "statBonusPercentByLevel", document.MaxLevel);
        float[] durabilityMultipliers = CompileCurve(document.DurabilityBonusPercentByLevel, "durabilityBonusPercentByLevel", document.MaxLevel);

        IReadOnlyList<EnhancementTierDefinition> tiers = document.Tiers ?? [];
        if (tiers.Count == 0)
        {
            throw new InvalidDataException("enhancement.json needs at least one tiers[] entry.");
        }

        EnhancementStep[][] tierSteps = new EnhancementStep[tiers.Count][];
        for (int t = 0; t < tiers.Count; t++)
        {
            EnhancementTierDefinition tier = tiers[t];
            if (tier.Tier != t + 1)
            {
                throw new InvalidDataException($"enhancement.json tiers[{t}] must have tier = {t + 1}.");
            }

            if (tier.GoldMultiplier < 1 || (t > 0 && tier.GoldMultiplier < tiers[t - 1].GoldMultiplier))
            {
                throw new InvalidDataException($"enhancement.json tier {tier.Tier}: goldMultiplier must be >= 1 and never fall with tier.");
            }

            uint ingot = ResolveTierItem(tier.Ingot, tier.Tier, "ingot", items);
            uint catalyst = ResolveTierItem(tier.Catalyst, tier.Tier, "catalyst", items);
            tierSteps[t] = new EnhancementStep[levels.Count];
            for (int i = 0; i < levels.Count; i++)
            {
                tierSteps[t][i] = CompileLevel(levels[i], i, document, tier.GoldMultiplier, ingot, catalyst, items);
            }
        }

        IReadOnlyList<EnhancementProtectionDefinition> protectionDefs = document.Protections ?? [];
        EnhancementProtection[] protections = new EnhancementProtection[protectionDefs.Count];
        for (int i = 0; i < protections.Length; i++)
        {
            EnhancementProtectionDefinition def = protectionDefs[i];
            if (!items.TryGetByCode(def.Item, out ItemCatalogEntry? item))
            {
                throw new InvalidDataException($"enhancement.json protection '{def.Item}' is not in items.json.");
            }

            if (!def.PreventsDowngrade && !def.PreventsDestroy)
            {
                throw new InvalidDataException($"enhancement.json protection '{def.Item}' prevents nothing.");
            }

            for (int j = 0; j < i; j++)
            {
                if (protections[j].ItemId == item.Id)
                {
                    throw new InvalidDataException($"enhancement.json lists protection '{def.Item}' twice.");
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
            (byte)announce.SuccessMinLevel,
            announce.Destroyed);
    }

    /// <summary>Gets the attempt row for an item of <paramref name="itemTier"/> currently at <paramref name="currentLevel"/>.</summary>
    /// <param name="currentLevel">Current item level.</param>
    /// <param name="itemTier">Item tier (clamped to <c>1..</c><see cref="TierCount"/>).</param>
    /// <param name="step">The row when the item can still be enhanced.</param>
    /// <returns><see langword="false"/> at or above <see cref="MaxLevel"/>.</returns>
    public bool TryGetStep(byte currentLevel, int itemTier, [NotNullWhen(true)] out EnhancementStep? step)
    {
        EnhancementStep[] steps = _tierSteps[this.TierIndex(itemTier)];
        if (currentLevel < steps.Length)
        {
            step = steps[currentLevel];
            return true;
        }

        step = null;
        return false;
    }

    /// <summary>Gets the forged stat multiplier at <paramref name="level"/> (<c>1 + statBonusPercentByLevel[level] / 100</c>).</summary>
    /// <param name="level">Enhancement level (clamped to <c>0..</c><see cref="MaxLevel"/>).</param>
    /// <returns>The multiplier (<c>1</c> at +0).</returns>
    public float GetStatMultiplier(byte level) => _statMultipliers[Math.Min(level, (byte)(_statMultipliers.Length - 1))];

    /// <summary>Gets the max-durability multiplier at <paramref name="level"/> (<c>1 + durabilityBonusPercentByLevel[level] / 100</c>).</summary>
    /// <param name="level">Enhancement level (clamped to <c>0..</c><see cref="MaxLevel"/>).</param>
    /// <returns>The multiplier (<c>1</c> at +0).</returns>
    public float GetDurabilityMultiplier(byte level) => _durabilityMultipliers[Math.Min(level, (byte)(_durabilityMultipliers.Length - 1))];

    /// <summary>Returns <paramref name="baseMaxDurability"/> scaled by the durability bonus of <paramref name="level"/>.</summary>
    /// <param name="baseMaxDurability">The item's unforged max durability.</param>
    /// <param name="level">Enhancement level.</param>
    /// <returns>The effective max durability (<c>0</c> for items without durability).</returns>
    public float GetEffectiveMaxDurability(float baseMaxDurability, byte level) =>
        baseMaxDurability <= 0f ? 0f : baseMaxDurability * this.GetDurabilityMultiplier(level);

    /// <summary>Looks up a protection scroll by item id.</summary>
    /// <param name="itemId">Scroll item id.</param>
    /// <param name="protection">The scroll when known.</param>
    /// <returns><see langword="true"/> when <paramref name="itemId"/> is a protection scroll.</returns>
    public bool TryGetProtection(uint itemId, out EnhancementProtection protection)
    {
        for (int i = 0; i < _protections.Length; i++)
        {
            if (_protections[i].ItemId == itemId)
            {
                protection = _protections[i];
                return true;
            }
        }

        protection = default;
        return false;
    }

    /// <summary>
    /// Rolls one attempt of <paramref name="step"/> and applies <paramref name="protection"/> (when given) to a failure.
    /// </summary>
    /// <param name="step">Attempt row.</param>
    /// <param name="random">Server-side deterministic stream.</param>
    /// <param name="protection">The scroll spent on the attempt, if any.</param>
    /// <returns>The outcome.</returns>
    public static EnhancementOutcome Roll(EnhancementStep step, ref DeterministicRandom random, EnhancementProtection? protection = null)
    {
        ArgumentNullException.ThrowIfNull(step);
        return Resolve(step, random.NextInt(0, WeightTotal), protection);
    }

    /// <summary>Maps a roll in <c>[0, 1000)</c> to the outcome of <paramref name="step"/>, then applies <paramref name="protection"/>.</summary>
    /// <param name="step">Attempt row.</param>
    /// <param name="roll">Roll in <c>[0, <see cref="WeightTotal"/>)</c>.</param>
    /// <param name="protection">The scroll spent on the attempt, if any.</param>
    /// <returns>The outcome.</returns>
    public static EnhancementOutcome Resolve(EnhancementStep step, int roll, EnhancementProtection? protection = null)
    {
        ArgumentNullException.ThrowIfNull(step);
        EnhancementOutcome raw;
        if (roll < step.SuccessPermille)
        {
            raw = EnhancementOutcome.Success;
        }
        else if (roll < step.SuccessPermille + step.NoChangePermille)
        {
            raw = EnhancementOutcome.NoChange;
        }
        else if (roll < step.SuccessPermille + step.NoChangePermille + step.DowngradePermille)
        {
            raw = EnhancementOutcome.Downgrade;
        }
        else
        {
            raw = EnhancementOutcome.Destroyed;
        }

        return Guard(raw, protection);
    }

    /// <summary>
    /// Returns the weights, in per mille, that <see cref="Roll"/> gives each outcome of <paramref name="step"/> with
    /// <paramref name="protection"/> spent: what a window may show the player before the attempt.
    /// </summary>
    /// <param name="step">Attempt row.</param>
    /// <param name="protection">The scroll spent on the attempt, if any.</param>
    /// <returns>The four weights; they sum to <see cref="WeightTotal"/>.</returns>
    public static (int Success, int NoChange, int Downgrade, int Destroy) GetOdds(EnhancementStep step, EnhancementProtection? protection = null)
    {
        ArgumentNullException.ThrowIfNull(step);
        Span<int> odds = stackalloc int[(int)EnhancementOutcome.Destroyed + 1];
        odds[(int)Guard(EnhancementOutcome.Success, protection)] += step.SuccessPermille;
        odds[(int)Guard(EnhancementOutcome.NoChange, protection)] += step.NoChangePermille;
        odds[(int)Guard(EnhancementOutcome.Downgrade, protection)] += step.DowngradePermille;
        odds[(int)Guard(EnhancementOutcome.Destroyed, protection)] += step.DestroyPermille;
        return (odds[(int)EnhancementOutcome.Success], odds[(int)EnhancementOutcome.NoChange],
            odds[(int)EnhancementOutcome.Downgrade], odds[(int)EnhancementOutcome.Destroyed]);
    }

    // What a scroll turns a rolled outcome into: the one rule both the roll and the shown odds follow.
    private static EnhancementOutcome Guard(EnhancementOutcome outcome, EnhancementProtection? protection)
    {
        if (protection is not { } guard)
        {
            return outcome;
        }

        if (outcome == EnhancementOutcome.Destroyed && guard.PreventsDestroy)
        {
            outcome = EnhancementOutcome.Downgrade;
        }

        return outcome == EnhancementOutcome.Downgrade && guard.PreventsDowngrade ? EnhancementOutcome.NoChange : outcome;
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
            throw new InvalidDataException($"enhancement.json levels[{index}] must have from = {index}.");
        }

        if (row.Success <= 0 || row.NoChange < 0 || row.Downgrade < 0 || row.Destroy < 0 ||
            row.Success + row.NoChange + row.Downgrade + row.Destroy != WeightTotal)
        {
            throw new InvalidDataException($"enhancement.json level {index}: weights must be non-negative, success > 0, and sum to {WeightTotal}.");
        }

        if (row.Downgrade > 0 && index < document.DowngradeMinLevel)
        {
            throw new InvalidDataException($"enhancement.json level {index} is below downgradeMinLevel and must not downgrade.");
        }

        if (row.Destroy > 0 && index < document.DestroyMinLevel)
        {
            throw new InvalidDataException($"enhancement.json level {index} is below destroyMinLevel and must not destroy.");
        }

        if (row.Gold < 0 || row.Ingots < 0 || row.Catalysts < 0)
        {
            throw new InvalidDataException($"enhancement.json level {index}: gold, ingots and catalysts must not be negative.");
        }

        IReadOnlyList<RecipeItemAmount> mats = row.Materials ?? [];
        int shared = mats.Count;
        RecipeIngredient[] materials = new RecipeIngredient[shared + (row.Ingots > 0 ? 1 : 0) + (row.Catalysts > 0 ? 1 : 0)];
        for (int k = 0; k < shared; k++)
        {
            RecipeItemAmount amount = mats[k];
            if (!items.TryGetByCode(amount.Item, out ItemCatalogEntry? item) || amount.Qty <= 0)
            {
                throw new InvalidDataException($"enhancement.json level {index}: material '{amount.Item}' is unknown or has qty <= 0.");
            }

            for (int j = 0; j < k; j++)
            {
                if (materials[j].ItemId == item.Id)
                {
                    throw new InvalidDataException($"enhancement.json level {index} lists material '{amount.Item}' twice.");
                }
            }

            if (item.Id == ingot || item.Id == catalyst)
            {
                throw new InvalidDataException($"enhancement.json level {index} lists the tier material '{amount.Item}' as a shared material.");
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
            throw new InvalidDataException($"enhancement.json level {index} spends no materials.");
        }

        return new EnhancementStep((byte)index, row.Success, row.NoChange, row.Downgrade, row.Destroy, row.Gold * goldMultiplier, materials);
    }

    private static float[] CompileCurve(IReadOnlyList<int>? percents, string field, int maxLevel)
    {
        if (percents is null || percents.Count != maxLevel + 1 || percents[0] != 0)
        {
            throw new InvalidDataException($"enhancement.json {field} needs {maxLevel + 1} entries (levels 0..{maxLevel}) starting at 0.");
        }

        float[] multipliers = new float[percents.Count];
        for (int i = 0; i < multipliers.Length; i++)
        {
            if (percents[i] < 0 || (i > 0 && percents[i] < percents[i - 1]))
            {
                throw new InvalidDataException($"enhancement.json {field} must not be negative or fall with level.");
            }

            multipliers[i] = 1f + (percents[i] / 100f);
        }

        return multipliers;
    }

    private static uint ResolveTierItem(string code, int tier, string field, ItemCatalog items) =>
        items.TryGetByCode(code, out ItemCatalogEntry? item)
            ? item.Id
            : throw new InvalidDataException($"enhancement.json tier {tier}: {field} '{code}' is not in items.json.");

    private int TierIndex(int itemTier) => Math.Clamp(itemTier, 1, _tierSteps.Length) - 1;
}
