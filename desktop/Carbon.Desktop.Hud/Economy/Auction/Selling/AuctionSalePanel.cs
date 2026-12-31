// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Economy.Auction.Browsing;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Economy.Auction.Selling;

/// <summary>
/// The pane of the own page while no listing is chosen: the price of the thing on the stage, what listing costs and what a
/// sale brings, and the button, which says why while it cannot be pressed.
/// </summary>
internal sealed class AuctionSalePanel
{
    private AuctionSaleState _state;

    /// <summary>Gets the text key of why the sale cannot be listed, or <see langword="null"/> when it can.</summary>
    public string? ReasonKey => _state switch
    {
        AuctionSaleState.Ready => null,
        AuctionSaleState.NoItem => "auction.sell.need_item",
        AuctionSaleState.NoPrice => "auction.sell.need_price",
        AuctionSaleState.PriceOutOfRange or _ => "auction.error.price_out_of_range",
    };

    public void Read(AuctionContents contents, AuctionViewState view, ReadOnlySpan<ItemSlot> bag)
    {
        ItemSlot chosen = Chosen(view, bag);
        _state = AuctionSale.Check(in chosen, view.Price.Text, contents.Terms);
    }

    public static ItemSlot Chosen(AuctionViewState view, ReadOnlySpan<ItemSlot> bag) =>
        (uint)view.SellSlot < PlayerInventoryLayout.BagLimit ? bag[view.SellSlot] : ItemSlot.Empty;

    public void DrawSkin(in HudWindowFrame f, in AuctionLayout layout, AuctionViewState view, bool pointerDown)
    {
        UiTextField.Draw(f.SpriteBatch, f.Skin, layout.Price, view.Price, f.Mouse is { } at && layout.Price.Contains(at));
        if (_state == AuctionSaleState.Ready)
        {
            for (int line = 0; line < 3; line++)
            {
                long gold = Amount(view, line);
                MoneyText.DrawSign(f.SpriteBatch, f.Skin, AuctionPrices.RightOf(in f, Line(in layout, line), gold), diamond: false);
            }
        }

        RectangleF sell = layout.PaneButton;
        UiButton.Draw(f.SpriteBatch, f.Skin, in sell, UiButtonKind.Primary, this.SellState(f.Mouse, in sell, pointerDown));
    }

    public void DrawText(in HudWindowFrame f, in AuctionLayout layout, AuctionViewState view, bool pointerDown)
    {
        if (view.SellSlot < 0)
        {
            AuctionWords.Center(in f, GameText.Get("auction.sell.pick"), layout.Stage, UiPalette.TextMuted);
        }

        UiTextField.DrawText(f.SpriteBatch, f.Skin, f.Font, layout.Price, view.Price, GameText.Get("auction.sell.price"));
        for (int line = 0; line < 3; line++)
        {
            RectangleF at = Line(in layout, line);
            AuctionWords.Left(
                in f, GameText.Get(line == 0 ? "auction.sell.fee" : line == 1 ? "auction.sell.tax" : "auction.sell.proceeds"), at.X, in at,
                line == 2 ? UiPalette.TextPrimary : UiPalette.TextMuted);
            if (_state == AuctionSaleState.Ready)
            {
                long gold = Amount(view, line);
                MoneyText.DrawText(f.SpriteBatch, f.Skin, f.Font, gold, AuctionPrices.RightOf(in f, in at, gold), diamond: false);
            }
            else
            {
                // Before there is an amount, the fee and the tax show their rates and the proceeds a dash.
                string none = line == 0 ? view.Labels.FeeRate : line == 1 ? view.Labels.TaxRate : "—";
                AuctionWords.Right(in f, none, at.Right - UiMetrics.Space2, in at, UiPalette.TextMuted);
            }
        }

        if (this.ReasonKey is { } reason)
        {
            AuctionWords.Center(in f, GameText.Get(reason), layout.PaneReason, UiPalette.TextWarm);
        }

        RectangleF sell = layout.PaneButton;
        UiButton.DrawLabel(
            f.SpriteBatch, f.Font, GameText.Get(view.ConfirmSell ? "auction.confirm" : "auction.sell.button"), in sell,
            this.SellState(f.Mouse, in sell, pointerDown));
    }

    public UiButtonState SellState(Vector2? mouse, in RectangleF sell, bool pointerDown) =>
        UiButton.Resolve(in sell, mouse, pointerDown, _state == AuctionSaleState.Ready);

    private static RectangleF Line(in AuctionLayout layout, int line) =>
        new(layout.Price.X, layout.Price.Bottom + 12f + (line * 22f), layout.Price.Width, 20f);

    private static long Amount(AuctionViewState view, int line) =>
        line == 0 ? view.SellFee : line == 1 ? view.SellTax : view.SellProceeds;
}
