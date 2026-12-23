// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Trading;

/// <summary>One item a trader profile may stock.</summary>
/// <param name="ItemId">Item id (resolved from the <c>items.json</c> code).</param>
/// <param name="Weight">Relative chance of being picked for a stock slot.</param>
/// <param name="MinQuantity">Least units stocked when picked.</param>
/// <param name="MaxQuantity">Most units stocked when picked.</param>
/// <param name="StyleMask">Village styles that stock it (bit per <see cref="TraderCatalog.StyleNames"/> index); 0 = all.</param>
/// <param name="DiamondPrice">Optional explicit unit price in Diamonds on Diamond-currency traders (<c>0</c> = use item <c>BasePrice</c>, ADR-081).</param>
/// <param name="Guaranteed">Stocked on every restock, in the first slots, at the profile markup with no price variance (ADR-105 D7).</param>
public readonly record struct TraderStockEntry(uint ItemId, int Weight, int MinQuantity, int MaxQuantity, byte StyleMask, long DiamondPrice = 0L, bool Guaranteed = false)
{
    /// <summary>Gets whether a village of <paramref name="style"/> stocks this entry.</summary>
    public bool AppliesTo(byte style) => this.StyleMask == 0 || (style < 8 && (this.StyleMask & (1 << style)) != 0);
}
