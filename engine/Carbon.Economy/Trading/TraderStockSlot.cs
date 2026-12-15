// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Economy.Trading;

/// <summary>One rolled stock slot: the item, how many units the epoch stocks and its price offset.</summary>
/// <param name="ItemId">Item id.</param>
/// <param name="Quantity">Units stocked.</param>
/// <param name="PriceOffsetPercent">Offset from the list price, within ± the profile variance.</param>
/// <param name="DiamondPrice">Optional explicit unit price in Diamonds on Diamond-currency traders (<c>0</c> = use item <c>BasePrice</c>, ADR-081).</param>
public readonly record struct TraderStockSlot(uint ItemId, int Quantity, int PriceOffsetPercent, long DiamondPrice = 0L);
