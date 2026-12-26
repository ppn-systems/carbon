// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Items.Enchanting;

/// <summary>The gold of enchanting and its services (<c>enchantments.json → cost</c>, ADR-052).</summary>
public sealed class EnchantCost
{
    private readonly long[] _baseGold;

    internal EnchantCost(long[] baseGold, int growthPercent, int maxGrowthMultiplier, int serviceGoldPercent)
    {
        _baseGold = baseGold;
        this.GrowthPercent = growthPercent;
        this.MaxGrowthMultiplier = maxGrowthMultiplier;
        this.ServiceGoldPercent = serviceGoldPercent;
    }

    /// <summary>Gets the cost growth per enchant ever applied, in percent.</summary>
    public int GrowthPercent { get; }

    /// <summary>Gets the cap of the cost growth factor.</summary>
    public int MaxGrowthMultiplier { get; }

    /// <summary>Gets the gold of a cleanse or reroll, in percent of the item's current grown enchant cost.</summary>
    public int ServiceGoldPercent { get; }

    /// <summary>
    /// Gets the gold an enchant on an item of <paramref name="itemTier"/> costs after <paramref name="appliedCount"/>
    /// earlier enchants: <c>base(tier) × (growth%)^count</c>, the factor capped at <see cref="MaxGrowthMultiplier"/>.
    /// </summary>
    /// <param name="itemTier">Item tier (clamped to 1..6).</param>
    /// <param name="appliedCount">Enchants ever applied to the item.</param>
    /// <returns>Gold.</returns>
    public long GetEnchantGold(int itemTier, int appliedCount)
    {
        long baseGold = _baseGold[Math.Clamp(itemTier, 1, EnchantmentCatalog.TierCount) - 1];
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
}
