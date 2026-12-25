// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Auction;

/// <summary>
/// The lower half of "My listings": the bag to pick from and the sale card with the picked item, its price, what listing
/// costs and what a sale brings, and the button, which says why while it cannot be pressed.
/// </summary>
internal sealed class AuctionSalePanel
{
    private readonly ItemCellState[] _bag = new ItemCellState[PlayerInventoryLayout.BagLimit];
    private AuctionSaleState _state;

    /// <summary>Gets the text key of why the sale cannot be listed, or <see langword="null"/> when it can.</summary>
    public string? ReasonKey => _state switch
    {
        AuctionSaleState.Ready => null,
        AuctionSaleState.NoItem => "auction.sell.need_item",
        AuctionSaleState.NoPrice => "auction.sell.need_price",
        AuctionSaleState.PriceOutOfRange or _ => "auction.error.price_out_of_range",
    };

    public void Read(
        ItemRules rules, Vector2? mouse, in AuctionLayout layout, AuctionContents contents, AuctionViewState view, ReadOnlySpan<ItemSlot> bag)
    {
        ItemSlot chosen = Chosen(view, bag);
        _state = AuctionSale.Check(in chosen, view.Price.Text, contents.Terms);
        BagPane pane = layout.Bag;
        for (int i = 0; i < _bag.Length; i++)
        {
            bool hover = !bag[i].IsEmpty && mouse is { } at && pane.SlotRect(i).Contains(at);
            _bag[i] = ItemCellState.Of(rules, in bag[i]) with
            {
                Chosen = i == view.SellSlot,
                Refused = bag[i].IsPerishable,
                Hover = hover,
            };
        }
    }

    public static ItemSlot Chosen(AuctionViewState view, ReadOnlySpan<ItemSlot> bag) =>
        (uint)view.SellSlot < PlayerInventoryLayout.BagLimit ? bag[view.SellSlot] : ItemSlot.Empty;

    public void DrawSkin(in HudWindowFrame f, in AuctionLayout layout, AuctionViewState view, ReadOnlySpan<ItemSlot> bag, bool pointerDown)
    {
        layout.Bag.Draw(f.SpriteBatch, f.Skin, _bag);
        UiSurface.DrawCard(f.SpriteBatch, f.Skin, layout.SaleCard);
        ItemCell.Draw(f.SpriteBatch, f.Skin, layout.SaleCell, ItemCellState.Of(f.World.Items.Rules, Chosen(view, bag)));
        UiTextField.Draw(f.SpriteBatch, f.Skin, layout.Price, view.Price, f.Mouse is { } at && layout.Price.Contains(at));
        if (_state == AuctionSaleState.Ready)
        {
            for (int line = 0; line < 3; line++)
            {
                long gold = Amount(view, line);
                MoneyText.DrawSign(f.SpriteBatch, f.Skin, AmountAt(in f, layout.SaleLine(line), gold), diamond: false);
            }
        }

        RectangleF sell = layout.Sell;
        UiButton.Draw(f.SpriteBatch, f.Skin, in sell, UiButtonKind.Primary, this.SellState(f.Mouse, in sell, pointerDown));
    }

    public void DrawIcons(in HudWindowFrame f, in AuctionLayout layout, AuctionViewState view, ReadOnlySpan<ItemSlot> bag)
    {
        layout.Bag.DrawIcons(f.Geometry, f.Art, _bag, f.AnimTime, f.Quality);
        ItemCell.DrawIcon(f.Geometry, f.Art, layout.SaleCell, ItemCellState.Of(f.World.Items.Rules, Chosen(view, bag)), f.AnimTime, f.Quality);
    }

    public void DrawText(
        in HudWindowFrame f, in AuctionLayout layout, AuctionViewState view, ReadOnlySpan<ItemSlot> bag, bool pointerDown)
    {
        layout.Bag.DrawText(f.SpriteBatch, f.Skin, f.Fonts, _bag, bag[.._bag.Length]);
        RectangleF cell = layout.SaleCell;
        ItemCellState picked = ItemCellState.Of(f.World.Items.Rules, Chosen(view, bag));
        ItemCell.DrawText(f.SpriteBatch, f.Skin, f.Fonts, cell, in picked);
        AuctionWords.Left(
            in f, view.Labels.Chosen, cell.Right + UiMetrics.Space2, cell,
            picked.Empty ? UiPalette.TextMuted : picked.Rarity.A > 0 ? picked.Rarity : UiPalette.TextPrimary);
        UiTextField.DrawText(f.SpriteBatch, f.Skin, f.Font, layout.Price, view.Price, GameText.Get("auction.sell.price"));

        for (int line = 0; line < 3; line++)
        {
            RectangleF at = layout.SaleLine(line);
            AuctionWords.Left(
                in f, GameText.Get(line == 0 ? "auction.sell.fee" : line == 1 ? "auction.sell.tax" : "auction.sell.proceeds"), at.X, at,
                line == 2 ? UiPalette.TextPrimary : UiPalette.TextMuted, UiMetrics.CaptionScale);
            if (_state == AuctionSaleState.Ready)
            {
                long gold = Amount(view, line);
                MoneyText.DrawText(f.SpriteBatch, f.Skin, f.Font, gold, AmountAt(in f, in at, gold), diamond: false);
            }
            else
            {
                // Before there is an amount, the fee and the tax show their rates and the proceeds a dash.
                string none = line == 0 ? view.Labels.FeeRate : line == 1 ? view.Labels.TaxRate : "—";
                AuctionWords.Right(in f, none, at.Right, at, UiPalette.TextMuted);
            }
        }

        if (this.ReasonKey is { } reason)
        {
            AuctionWords.Left(in f, GameText.Get(reason), layout.SaleReason.X, layout.SaleReason, UiPalette.TextWarm);
        }

        RectangleF sell = layout.Sell;
        UiButton.DrawLabel(
            f.SpriteBatch, f.Font, GameText.Get(view.ConfirmSell ? "auction.confirm" : "auction.sell.button"), in sell,
            this.SellState(f.Mouse, in sell, pointerDown));
    }

    private static long Amount(AuctionViewState view, int line) =>
        line == 0 ? view.SellFee : line == 1 ? view.SellTax : view.SellProceeds;

    private static Vector2 AmountAt(in HudWindowFrame f, in RectangleF line, long gold) =>
        new(MathF.Floor(line.Right - MoneyText.Measure(f.Skin, f.Font, gold)), line.Y + (line.Height * 0.5f));

    public UiButtonState SellState(Vector2? mouse, in RectangleF sell, bool pointerDown) =>
        UiButton.Resolve(in sell, mouse, pointerDown, _state == AuctionSaleState.Ready);
}
