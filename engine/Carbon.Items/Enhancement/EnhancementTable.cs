// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;
using Carbon.Contracts.Items.Forge;

namespace Carbon.Items.Enhancement;

/// <summary>
/// The forge enhancement rules of <c>enhancement.json</c> (ADR-024), built by <see cref="EnhancementCompiler"/>: the stat and
/// durability bonus per level, the safe thresholds, the protection scrolls, and one attempt row per item tier and level
/// (gold = level gold x tier multiplier; materials = the level's shared materials plus the tier's ingots and catalysts).
/// Immutable; the server and each synced client hold one per <see cref="Catalog.ItemRules"/>.
/// </summary>
public sealed class EnhancementTable
{
    private readonly EnhancementStep[][] _tierSteps;
    private readonly EnhancementProtection[] _protections;
    private readonly float[] _statMultipliers;
    private readonly float[] _durabilityMultipliers;

    internal EnhancementTable(
        EnhancementStep[][] tierSteps,
        EnhancementProtection[] protections,
        float[] statMultipliers,
        float[] durabilityMultipliers,
        byte downgradeMinLevel,
        byte destroyMinLevel,
        EnhancementAnnounceRules announce)
    {
        _tierSteps = tierSteps;
        _protections = protections;
        _statMultipliers = statMultipliers;
        _durabilityMultipliers = durabilityMultipliers;
        this.DowngradeMinLevel = downgradeMinLevel;
        this.DestroyMinLevel = destroyMinLevel;
        this.Announce = announce;
    }

    /// <summary>Gets the highest level the forge can reach.</summary>
    public byte MaxLevel => (byte)_tierSteps[0].Length;

    /// <summary>Gets the number of item tiers with their own costs; higher item tiers use the last one.</summary>
    internal int TierCount => _tierSteps.Length;

    /// <summary>Gets the lowest current level from which a failure may drop a level.</summary>
    public byte DowngradeMinLevel { get; }

    /// <summary>Gets the lowest current level from which a failure may destroy the item.</summary>
    public byte DestroyMinLevel { get; }

    /// <summary>Gets when an attempt is announced world-wide.</summary>
    public EnhancementAnnounceRules Announce { get; }

    /// <summary>Returns whether an attempt with <paramref name="outcome"/> that left the item at <paramref name="newLevel"/> is announced world-wide.</summary>
    /// <param name="outcome">Rolled outcome.</param>
    /// <param name="newLevel">Level after the attempt.</param>
    /// <returns><see langword="true"/> for a success at or above the announce rules' level, or a destroyed item when they announce those.</returns>
    public bool IsAnnounced(EnhancementOutcome outcome, byte newLevel) =>
        (outcome == EnhancementOutcome.Success && this.Announce.SuccessMinLevel > 0 && newLevel >= this.Announce.SuccessMinLevel)
        || (outcome == EnhancementOutcome.Destroyed && this.Announce.Destroyed);

    /// <summary>Gets the scroll <paramref name="itemId"/> when it can change something on <paramref name="step"/>.</summary>
    /// <param name="itemId">Item id of the scroll.</param>
    /// <param name="step">Attempt row.</param>
    /// <param name="protection">The scroll.</param>
    /// <returns><see langword="false"/> for an item that is no scroll, or a scroll with nothing to keep there.</returns>
    public bool TryGetProtectionFor(uint itemId, EnhancementStep step, out EnhancementProtection protection) =>
        this.TryGetProtection(itemId, out protection) && protection.AppliesTo(step);

    /// <summary>Gets every attempt row of an item of <paramref name="itemTier"/>, indexed by current level.</summary>
    /// <param name="itemTier">Item tier (clamped to <c>1..</c><see cref="TierCount"/>).</param>
    /// <returns>The rows.</returns>
    public ReadOnlySpan<EnhancementStep> GetSteps(int itemTier) => _tierSteps[this.TierIndex(itemTier)];

    /// <summary>Gets every protection scroll.</summary>
    public ReadOnlySpan<EnhancementProtection> Protections => _protections;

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

    private int TierIndex(int itemTier) => Math.Clamp(itemTier, 1, _tierSteps.Length) - 1;
}
