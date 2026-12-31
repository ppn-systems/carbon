// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Economy.Trading;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Economy.Trade;

/// <summary>One side of the trade as its closing line tells it: the cart to buy, or the sale.</summary>
internal readonly record struct TradeSide(
    RectangleF Total,
    RectangleF Clear,
    RectangleF Action,
    RectangleF Status,
    int Lines,
    long Sum,
    bool IsBuy,
    bool IsPending,
    bool PricesChanged,
    bool NeedsEnhancedConfirm,
    bool NeedsFavoriteConfirm,
    bool UsesDiamonds)
{
    public static TradeSide Buying(in TradeView view) => new(
        view.Layout.BuyTotal, view.Layout.ClearBuy, view.Layout.Buy, view.Layout.GoodsStatus,
        view.Basket.Cart.Lines.Count, view.Basket.Cart.Total, true, view.Basket.Cart.IsPending, view.Basket.Cart.PricesChanged, false, false,
        view.Trader.UsesDiamonds);

    public static TradeSide Selling(in TradeView view) => new(
        view.Layout.SellTotal, view.Layout.ClearSale, view.Layout.Sell, view.Layout.SaleStatus,
        view.Basket.Sale.Lines.Count, view.Basket.Sale.Total, false, view.Basket.Sale.IsPending, view.Basket.Sale.PricesChanged,
        view.Basket.Sale.Warnings.NeedsEnhancedConfirm, view.Basket.Sale.Warnings.NeedsFavoriteConfirm, view.Trader.UsesDiamonds);

    /// <summary>Gets whether the next press answers a question instead of staging anew.</summary>
    public bool Asks => this.PricesChanged || this.NeedsEnhancedConfirm || this.NeedsFavoriteConfirm;

    public bool Affords(long balance) => !this.IsBuy || this.Sum <= balance;

    public string ActionLabel => GameText.Get(this.Asks ? "trade_basket.confirm" : this.IsBuy ? "trade_basket.buy" : "trade_basket.sell");

    /// <summary>Gets the one line that says why the trade waits or what the next press means, or nothing.</summary>
    public (string? Text, ColorRgba Color) Notice(long balance) =>
        this.Lines == 0 ? (null, UiPalette.TextMuted)
        : this.IsPending ? (GameText.Get("trade_basket.waiting"), UiPalette.TextMuted)
        : this.PricesChanged ? (GameText.Get("trade_basket.prices_changed"), UiPalette.TextWarm)
        : this.NeedsFavoriteConfirm ? (GameText.Get("trade_basket.favorite_warning"), UiPalette.TextWarm)
        : this.NeedsEnhancedConfirm ? (GameText.Get("trade_basket.enhanced_warning"), UiPalette.TextWarm)
        : !this.Affords(balance) ? (TradeRefusalTexts.TooLittle(this.UsesDiamonds), UiPalette.DangerText)
        : (null, UiPalette.TextMuted);
}
