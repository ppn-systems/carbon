// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;

namespace Carbon.Economy.Trading;

/// <summary>Maps <see cref="TradeOutcome"/> to the wire status.</summary>
public static class TradeOutcomeExtensions
{
    /// <summary>Gets the wire status of a result.</summary>
    public static OpStatus ToOpStatus(this TradeOutcome result) => result switch
    {
        TradeOutcome.Ok => OpStatus.Ok,
        TradeOutcome.UnknownTrader => OpStatus.NotFound,
        TradeOutcome.InvalidRequest => OpStatus.Invalid,
        TradeOutcome.StaleEpoch or TradeOutcome.SoldOut or TradeOutcome.InsufficientFunds => OpStatus.Conflict,
        TradeOutcome.InventoryFull => OpStatus.InventoryFull,
        _ => OpStatus.Invalid,
    };
}
