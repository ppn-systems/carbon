// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Items.Traders;

/// <summary>Direction of an all-or-nothing trader basket or cart batch.</summary>
public enum TradeBatchKind : byte
{
    /// <summary>Unspecified trade batch direction.</summary>
    None = 0,

    /// <summary>Selling items from the player's bag to the trader.</summary>
    Sell = 1,

    /// <summary>Buying items from the trader's stock into the player's bag.</summary>
    Buy = 2,
}
