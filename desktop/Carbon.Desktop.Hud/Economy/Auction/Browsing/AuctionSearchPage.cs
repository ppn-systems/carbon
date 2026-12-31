// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Ports;
using System;
using System.Numerics;
using Carbon.Contracts.Items.Auctions;
using Carbon.Contracts.Items.Inventory;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Economy.Auction.Browsing;

/// <summary>
/// The browse tab: the search line with its chips, all of a page's listings in two columns with the chosen one marked, and
/// the pager.
/// </summary>
internal sealed class AuctionSearchPage
{
    private readonly IWorldInventoryView _inventory;
    private readonly IWorldEconomyView _economy;

    internal AuctionSearchPage(IWorldInventoryView inventory, IWorldEconomyView economy)
    {
        _inventory = inventory;
        _economy = economy;
    }

    public void DrawSkin(in HudWindowFrame f, in AuctionLayout layout, AuctionContents contents, AuctionViewState view, bool pointerDown)
    {
        UiTextField.Draw(f.SpriteBatch, f.Skin, layout.Name, view.Name, Hovered(layout.Name, f.Mouse), magnifier: true);
        UiChip.Draw(f.SpriteBatch, f.Skin, layout.Category, view.Category != ItemCategory.None || view.Open == AuctionFilter.Category, Hovered(layout.Category, f.Mouse));
        UiChip.Draw(f.SpriteBatch, f.Skin, layout.Tier, view.Tier != AuctionLimits.Any || view.Open == AuctionFilter.Tier, Hovered(layout.Tier, f.Mouse));
        UiChip.Draw(f.SpriteBatch, f.Skin, layout.Sort, view.Open == AuctionFilter.Sort, Hovered(layout.Sort, f.Mouse));
        ulong chosen = AuctionPick.Found(contents, view)?.Id ?? 0UL;
        AuctionRow[] rows = view.Labels.Found;
        for (int i = 0; i < rows.Length && i < contents.Found.Count; i++)
        {
            AuctionEntry entry = contents.Found[i];
            RectangleF line = layout.Found(i);
            ItemRow.Draw(
                f.SpriteBatch, f.Skin, in line, ItemCellState.Of(_inventory.Items.Rules, entry.Item), Hovered(line, f.Mouse),
                entry.Id == chosen);
            Vector2 price = AuctionPrices.RightOf(in f, in line, rows[i].Gold);
            bool affordable = entry.Gold <= _economy.LocalPlayerGold;
            MoneyText.DrawSign(f.SpriteBatch, f.Skin, price, diamond: false, affordable);
            if (!affordable)
            {
                MoneyText.DrawCross(f.SpriteBatch, f.Skin, price);
            }
        }

        UiPager.Draw(f.SpriteBatch, f.Skin, layout.Pager, contents.Page, Pages(contents), f.Mouse, pointerDown);
    }

    public void DrawIcons(in HudWindowFrame f, in AuctionLayout layout, AuctionContents contents)
    {
        for (int i = 0; i < contents.Found.Count && i < AuctionLimits.PageSize; i++)
        {
            ItemRow.DrawIcon(
                f.Geometry, f.Art, layout.Found(i), ItemCellState.Of(_inventory.Items.Rules, contents.Found[i].Item), f.AnimTime, f.Quality);
        }
    }

    public void DrawText(in HudWindowFrame f, in AuctionLayout layout, AuctionContents contents, AuctionViewState view)
    {
        AuctionLabels labels = view.Labels;
        UiTextField.DrawText(f.SpriteBatch, f.Skin, f.Font, layout.Name, view.Name, GameText.Get("auction.search.name"), magnifier: true);
        UiChip.DrawText(f.SpriteBatch, f.Font, labels.Category, layout.Category, view.Category != ItemCategory.None);
        UiChip.DrawText(f.SpriteBatch, f.Font, labels.Tier, layout.Tier, view.Tier != AuctionLimits.Any);
        UiChip.DrawText(f.SpriteBatch, f.Font, labels.Sort, layout.Sort, on: false);
        if (labels.Found.Length == 0)
        {
            AuctionWords.Center(in f, GameText.Get("auction.search.empty"), layout.Found(2) with { Width = layout.Goods.Width }, UiPalette.TextMuted);
        }

        for (int i = 0; i < labels.Found.Length && i < contents.Found.Count; i++)
        {
            AuctionEntry entry = contents.Found[i];
            AuctionRow row = labels.Found[i];
            RectangleF line = layout.Found(i);
            ItemRow.DrawText(
                f.SpriteBatch, f.Skin, f.Fonts, in line, ItemCellState.Of(_inventory.Items.Rules, entry.Item), row.Title, row.Second,
                AuctionPrices.Room(in f, row.Gold, entry.Gold <= _economy.LocalPlayerGold));
            MoneyText.DrawText(
                f.SpriteBatch, f.Skin, f.Font, row.Gold, AuctionPrices.RightOf(in f, in line, row.Gold), diamond: false,
                entry.Gold <= _economy.LocalPlayerGold);
        }

        UiPager.DrawText(f.SpriteBatch, f.Font, layout.Pager, contents.Page, Pages(contents));
        RectangleF total = layout.Total;
        AuctionWords.Left(in f, labels.Total, total.X, in total, UiPalette.TextMuted);
    }

    private static int Pages(AuctionContents contents) =>
        Math.Max(1, (contents.Total + AuctionLimits.PageSize - 1) / AuctionLimits.PageSize);

    private static bool Hovered(RectangleF rect, Vector2? mouse) => mouse is { } at && rect.Contains(at);
}
