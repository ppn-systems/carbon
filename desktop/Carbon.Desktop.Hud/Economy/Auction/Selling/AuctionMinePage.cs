// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Ports;
using System;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Economy.Auction.Browsing;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Economy.Auction.Selling;

/// <summary>"My listings": the listings in two columns, a press choosing one into the pane, and the bag to sell from.</summary>
internal sealed class AuctionMinePage
{
    private readonly IWorldInventoryView _inventory;

    internal AuctionMinePage(IWorldInventoryView inventory) => _inventory = inventory;

    private readonly ItemCellState[] _bag = new ItemCellState[PlayerInventoryLayout.BagLimit];

    public void Read(in HudWindowFrame f, in AuctionLayout layout, AuctionViewState view, ReadOnlySpan<ItemSlot> bag)
    {
        BagPane pane = layout.Bag;
        for (int i = 0; i < _bag.Length; i++)
        {
            bool hover = !bag[i].IsEmpty && f.Mouse is { } at && pane.SlotRect(i).Contains(at);
            _bag[i] = ItemCellState.Of(_inventory.Items.Rules, in bag[i]) with
            {
                Chosen = i == view.SellSlot && view.ChosenOwn == 0UL,
                Refused = bag[i].IsPerishable,
                Hover = hover,
            };
        }
    }

    public void DrawSkin(in HudWindowFrame f, in AuctionLayout layout, AuctionContents contents, AuctionViewState view)
    {
        AuctionRow[] rows = view.Labels.Mine;
        for (int i = 0; i < rows.Length && i < contents.Mine.Count; i++)
        {
            AuctionEntry entry = contents.Mine[i];
            RectangleF line = layout.Mine(i);
            ItemRow.Draw(
                f.SpriteBatch, f.Skin, in line, ItemCellState.Of(_inventory.Items.Rules, entry.Item),
                f.Mouse is { } at && line.Contains(at), entry.Id == view.ChosenOwn);
            MoneyText.DrawSign(f.SpriteBatch, f.Skin, AuctionPrices.RightOf(in f, in line, rows[i].Gold), diamond: false);
        }

        layout.Bag.Draw(f.SpriteBatch, f.Skin, _bag);
    }

    public void DrawIcons(in HudWindowFrame f, in AuctionLayout layout, AuctionContents contents)
    {
        for (int i = 0; i < contents.Mine.Count && i < AuctionLayout.MineRows; i++)
        {
            ItemRow.DrawIcon(
                f.Geometry, f.Art, layout.Mine(i), ItemCellState.Of(_inventory.Items.Rules, contents.Mine[i].Item), f.AnimTime, f.Quality);
        }

        layout.Bag.DrawIcons(f.Geometry, f.Art, _bag, f.AnimTime, f.Quality);
    }

    public void DrawText(in HudWindowFrame f, in AuctionLayout layout, AuctionContents contents, AuctionViewState view, ReadOnlySpan<ItemSlot> bag)
    {
        RectangleF caption = layout.MineCaption;
        AuctionWords.Left(in f, view.Labels.MineHeader, caption.X, in caption, UiPalette.TextMuted);
        AuctionRow[] rows = view.Labels.Mine;
        if (rows.Length == 0)
        {
            RectangleF empty = layout.Mine(2) with { Width = layout.Goods.Width };
            AuctionWords.Center(in f, GameText.Get("auction.mine.empty"), in empty, UiPalette.TextMuted);
        }

        for (int i = 0; i < rows.Length && i < contents.Mine.Count; i++)
        {
            AuctionRow row = rows[i];
            RectangleF line = layout.Mine(i);
            ItemRow.DrawText(
                f.SpriteBatch, f.Skin, f.Fonts, in line, ItemCellState.Of(_inventory.Items.Rules, contents.Mine[i].Item), row.Title,
                row.Second, AuctionPrices.Room(in f, row.Gold));
            MoneyText.DrawText(f.SpriteBatch, f.Skin, f.Font, row.Gold, AuctionPrices.RightOf(in f, in line, row.Gold), diamond: false);
        }

        layout.Bag.DrawText(f.SpriteBatch, f.Skin, f.Fonts, _bag, bag[.._bag.Length]);
    }
}
