// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Economy.Trading;

/// <summary>Outcome of a trader purchase. On failure nothing changed.</summary>
public enum TradeOutcome : byte
{
    /// <summary>Bought.</summary>
    Ok = 0,

    /// <summary>The trader's profile is unknown.</summary>
    UnknownTrader = 1,

    /// <summary>The stock slot or quantity is out of range.</summary>
    InvalidRequest = 2,

    /// <summary>The trader restocked since the buyer's view: prices and stock changed.</summary>
    StaleEpoch = 3,

    /// <summary>Fewer units remain than requested.</summary>
    SoldOut = 4,

    /// <summary>The buyer cannot afford it.</summary>
    InsufficientFunds = 5,

    /// <summary>The items do not fit in the buyer's bag.</summary>
    InventoryFull = 6,
}
