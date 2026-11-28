// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;

namespace Carbon.Economy.Trading;

/// <summary>Maps <see cref="TradeResult"/> to the wire status.</summary>
public static class TradeResultExtensions
{
    /// <summary>Gets the wire status of a result.</summary>
    public static OpStatus ToOpStatus(this TradeResult result) => result switch
    {
        TradeResult.Ok => OpStatus.Ok,
        TradeResult.UnknownTrader => OpStatus.NotFound,
        TradeResult.InvalidRequest => OpStatus.Invalid,
        TradeResult.StaleEpoch or TradeResult.SoldOut or TradeResult.InsufficientFunds => OpStatus.Conflict,
        TradeResult.InventoryFull => OpStatus.InventoryFull,
        _ => OpStatus.Invalid,
    };
}
