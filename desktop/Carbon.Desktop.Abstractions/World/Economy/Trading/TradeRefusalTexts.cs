// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;
using Carbon.Contracts.Items.Traders;
using Carbon.Desktop.Abstractions.Localization;

namespace Carbon.Desktop.Abstractions.World.Economy.Trading;

/// <summary>What is said of a batch the merchant refused.</summary>
public static class TradeRefusalTexts
{
    /// <summary>
    /// Gets what is said of too little money for the cart: the window, its notice and the server's refusal all ask here,
    /// so each names what the trader takes.
    /// </summary>
    public static string TooLittle(bool usesDiamonds) =>
        GameText.Get(usesDiamonds ? "trade_basket.not_enough_diamonds" : "trade_basket.not_enough_gold");

    /// <summary>Gets the toast for a refused batch of a trader that takes Diamonds or Gold.</summary>
    public static string Failure(in TradeBatchReply reply, bool usesDiamonds) => reply.Error switch
    {
        TradeBatchError.BagChanged => GameText.Get("trade_basket.failed_bag_changed"),
        TradeBatchError.NotSellable => GameText.Get("trade_basket.failed_not_sellable"),
        TradeBatchError.PricesChanged => GameText.Get("trade_basket.failed_prices_changed"),
        TradeBatchError.SoldOut => GameText.Get("trade_basket.failed_sold_out"),
        TradeBatchError.NotEnoughGold => TooLittle(usesDiamonds),
        TradeBatchError.BagFull => GameText.Get("trade_basket.failed_bag_full"),
        TradeBatchError.WalletFull => GameText.Get("trade_basket.failed_wallet_full"),
        TradeBatchError.None or TradeBatchError.InvalidRequest or TradeBatchError.DuplicateLine => reply.Status == OpStatus.OutOfRange
            ? GameText.Get("trade_basket.failed_too_far")
            : GameText.Get("trade_basket.failed"),
        _ => GameText.Get("trade_basket.failed"),
    };
}
