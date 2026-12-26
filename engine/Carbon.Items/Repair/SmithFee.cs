// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Items.Definitions;

namespace Carbon.Items.Repair;

/// <summary>The blacksmith's gold fee: <c>basePrice x percentOfBasePrice% x rarity% x restored share</c>, at least the minimum.</summary>
public sealed class SmithFee
{
    private const long Divisor = 100L * 100L * 1000L;

    private readonly RarityPercents _rarity;

    internal SmithFee(int percentOfBasePrice, long minimum, RarityPercents rarity)
    {
        this.PercentOfBasePrice = percentOfBasePrice;
        this.Minimum = minimum;
        _rarity = rarity;
    }

    /// <summary>Gets the fee of a full repair, in percent of the base price (before rarity).</summary>
    public int PercentOfBasePrice { get; }

    /// <summary>Gets the smallest fee.</summary>
    public long Minimum { get; }

    internal long For(ItemCatalogEntry item, float restored, float max)
    {
        int rarity = _rarity.For(item.Rarity);
        long restoredPermille = (long)Math.Clamp(MathF.Ceiling(restored * 1000f / max), 1f, 1000f);
        long numerator = item.BasePrice * this.PercentOfBasePrice * rarity * restoredPermille;
        long fee = (numerator + Divisor - 1) / Divisor;
        return Math.Max(this.Minimum, fee);
    }
}
