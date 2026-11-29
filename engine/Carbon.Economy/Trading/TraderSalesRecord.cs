// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Economy.Trading;

/// <summary>Units sold by one trader in one restock epoch: the only trader state, persisted in <c>trader_stock</c>.</summary>
/// <param name="TraderKey">Trader key.</param>
/// <param name="Epoch">Restock epoch the counts belong to.</param>
/// <param name="Sold">Units sold per stock slot.</param>
public sealed record TraderSalesRecord(ulong TraderKey, long Epoch, int[] Sold);
