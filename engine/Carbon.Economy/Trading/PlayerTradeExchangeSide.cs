// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Economy.Currency;
using Carbon.Items.Containers;

namespace Carbon.Economy.Trading;

/// <summary>One side of a player trade as the swap sees it (ADR-059).</summary>
/// <param name="Bag">The side's bag.</param>
/// <param name="Wallet">The side's wallet.</param>
/// <param name="OwnerId">The id the other side's ledger entries name as counterparty.</param>
/// <param name="Lines">The offered lines, each with the item as it was offered.</param>
/// <param name="Gold">The offered gold.</param>
public readonly record struct PlayerTradeExchangeSide(
    InventoryContainer Bag,
    Wallet Wallet,
    ulong OwnerId,
    IReadOnlyList<PlayerTradeLine> Lines,
    long Gold);
