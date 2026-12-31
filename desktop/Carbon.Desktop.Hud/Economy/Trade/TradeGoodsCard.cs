// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Ports;
using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Economy.Trade;

/// <summary>The trader's goods: a row each with its price and what is left, and the cart's total under them.</summary>
internal sealed class TradeGoodsCard
{
    private readonly IWorldInventoryView _inventory;

    internal TradeGoodsCard(IWorldInventoryView inventory) => _inventory = inventory;

    private const float SecondLineY = 24f;

    private readonly CachedLabel<(int Seconds, int Version, bool Departs)> _restock = new();
    private readonly CachedLabel<(int Left, int Version)>[] _left = CachedLabel<(int Left, int Version)>.Rows(TradeModalLayout.MaxStockRows);

    public void DrawSkin(in HudWindowFrame f, in TradeView view, TradeScrollBars bars)
    {
        TradeModalLayout layout = view.Layout;
        UiSurface.DrawCard(f.SpriteBatch, f.Skin, layout.Goods);
        for (int i = 0; i < layout.StockRows; i++)
        {
            int stock = layout.FirstStock + i;
            RectangleF row = layout.StockRow(i);
            ItemCellState item = this.Item(in view, stock);
            bool soldOut = TradeWindowRules.IsSoldOut(view.Trader, view.Basket, stock);
            ItemRow.Draw(f.SpriteBatch, f.Skin, in row, in item, !soldOut && view.Over(in row), chosen: false);
            int inCart = view.Basket.Cart.InCartAt(stock);
            if (inCart > 0)
            {
                f.Skin.DrawEdge(f.SpriteBatch, in row, UiSide.Left, UiRow.ChosenBarWidth, UiPalette.ReservedMark);
            }

            bool affordable = Affords(in view, stock);
            Vector2 price = PriceAt(f.Skin, in row, affordable);
            MoneyText.DrawSign(f.SpriteBatch, f.Skin, price, view.Trader.UsesDiamonds, affordable);
            if (!affordable)
            {
                MoneyText.DrawCross(f.SpriteBatch, f.Skin, price);
            }

            if (ShowsStepper(in view, in row, stock))
            {
                UiStepper.Draw(
                    f.SpriteBatch, f.Skin, TradeModalLayout.StockStepper(in row), inCart, 0, view.Trader.Offers[stock].Remaining, hasMax: false, view.Mouse, view.PointerDown);
            }
        }

        bars.DrawGoods(in f, in view);
        TradeFooter.DrawSkin(in f, in view, TradeSide.Buying(in view));
    }

    public void DrawIcons(in HudWindowFrame f, in TradeView view)
    {
        for (int i = 0; i < view.Layout.StockRows; i++)
        {
            int stock = view.Layout.FirstStock + i;
            RectangleF row = view.Layout.StockRow(i);
            ItemCellState item = this.Item(in view, stock);
            ItemRow.DrawIcon(f.Geometry, f.Art, row, in item, f.AnimTime, f.Quality);
        }
    }

    public void DrawText(in HudWindowFrame f, in TradeView view)
    {
        TradeModalLayout layout = view.Layout;
        this.DrawCaption(in f, in view);
        Span<char> number = stackalloc char[12];
        for (int i = 0; i < layout.StockRows; i++)
        {
            int stock = layout.FirstStock + i;
            RectangleF row = layout.StockRow(i);
            ItemCellState item = this.Item(in view, stock);

            // A second line of one blank keeps the name on the top line; price and stock are written below it.
            // A long name is cut before the stepper, which reaches up into its line.
            float stepper = ShowsStepper(in view, in row, stock) ? row.Right - TradeModalLayout.StockStepper(in row).X : 0f;
            ItemRow.DrawText(f.SpriteBatch, f.Skin, f.Fonts, in row, in item, _inventory.Items.GetDisplayName(view.Trader.Offers[stock].ItemId), " ", stepper);

            int price = view.Trader.Offers[stock].UnitPrice;
            bool affordable = Affords(in view, stock);
            Vector2 at = PriceAt(f.Skin, in row, affordable);
            MoneyText.DrawText(f.SpriteBatch, f.Skin, f.Font, price, at, view.Trader.UsesDiamonds, affordable, UiMetrics.CaptionScale);

            int left = Math.Max(0, view.Trader.Offers[stock].Remaining - view.Basket.Cart.InCartAt(stock));
            bool soldOut = view.Trader.Offers[stock].Remaining == 0;
            string text = soldOut
                ? GameText.Get("trade.sold_out")
                : _left[i].Get((left, GameText.Current.Version), static k => GameText.Format("trade.left", new TextArg("count", k.Left)));
            float after = at.X + MoneyText.Measure(f.Skin, f.Font, price, UiMetrics.CaptionScale) + UiMetrics.Space3;
            float end = ShowsStepper(in view, in row, stock) ? TradeModalLayout.StockStepper(in row).X : row.Right;
            TradeText.Draw(
                f.SpriteBatch, f.Font, text, after, TradeText.Top(f.Font, PriceMiddle(in row)), end - after - UiMetrics.Space1,
                soldOut ? UiPalette.DangerText : UiPalette.TextMuted);

            if (ShowsStepper(in view, in row, stock))
            {
                int length = GameText.Numbers.Quantity(view.Basket.Cart.InCartAt(stock), number);
                UiStepper.DrawText(f.SpriteBatch, f.Font, TradeModalLayout.StockStepper(in row), number[..length], default);
            }
        }

        TradeFooter.DrawText(in f, in view, TradeSide.Buying(in view));
    }

    // The stepper of a row shows where the player is, and stays on what is already in the cart.
    private static bool ShowsStepper(in TradeView view, in RectangleF row, int stock) => view.Basket.Cart.InCartAt(stock) > 0 || view.Over(in row);

    private ItemCellState Item(in TradeView view, int stock) =>
        ItemCellState.OfStack(_inventory.Items.Rules, view.Trader.Offers[stock].ItemId) with
        {
            Refused = TradeWindowRules.IsSoldOut(view.Trader, view.Basket, stock),
        };

    private static bool Affords(in TradeView view, int stock) => view.Balance >= view.Trader.Offers[stock].UnitPrice;

    // A price one cannot pay starts further right: its cross stands where the coin would.
    private static Vector2 PriceAt(NineSliceUiSkin skin, in RectangleF row, bool affordable) =>
        new(ItemRow.CellRect(in row).Right + UiMetrics.Space2 + MoneyText.Indent(skin, affordable), PriceMiddle(in row));

    private static float PriceMiddle(in RectangleF row) => row.Y + SecondLineY + 6f;

    // The caption line holds the time to new goods; a wandering trader counts down to leaving.
    private void DrawCaption(in HudWindowFrame f, in TradeView view)
    {
        int seconds = view.Trader.SecondsUntilRestock(DateTimeOffset.UtcNow);
        string restock = _restock.Get(
            (seconds, GameText.Current.Version, !view.Sells),
            static k => GameText.Format(k.Departs ? "trade.leaves_in" : "trade.restock_in", new TextArg("time", DurationTextFormatter.FormatClock(k.Seconds))));
        CaptionLine.Draw(f.SpriteBatch, f.Font, view.Layout.GoodsCaption, GameText.Get("trade.stock"), restock);
    }
}
