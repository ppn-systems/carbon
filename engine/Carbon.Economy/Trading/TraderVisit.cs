// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Trading;

/// <summary>A buyer standing at a trader: which trader, when, and the buyer's level, which prices its goods.</summary>
/// <param name="Trader">The trader.</param>
/// <param name="UnixSeconds">Server wall-clock time.</param>
/// <param name="BuyerLevel">Buyer level (consumable price bands).</param>
public readonly record struct TraderVisit(TraderIdentity Trader, long UnixSeconds, int BuyerLevel);
