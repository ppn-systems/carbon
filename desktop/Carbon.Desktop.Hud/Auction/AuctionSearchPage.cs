// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Auction;

/// <summary>The browse tab: the search line, one compact row for each of a page's listings and the pager.</summary>
internal sealed class AuctionSearchPage
{
    public void DrawSkin(in HudWindowFrame f, in AuctionLayout layout, AuctionContents contents, AuctionViewState view, bool pointerDown)
    {
        UiTextField.Draw(f.SpriteBatch, f.Skin, layout.Name, view.Name, Hovered(layout.Name, f.Mouse), magnifier: true);
        UiChip.Draw(f.SpriteBatch, f.Skin, layout.Category, view.Category != AuctionLimits.Any, Hovered(layout.Category, f.Mouse));
        UiChip.Draw(f.SpriteBatch, f.Skin, layout.Tier, view.Tier != AuctionLimits.Any, Hovered(layout.Tier, f.Mouse));
        RectangleF sort = layout.Sort;
        UiButton.Draw(f.SpriteBatch, f.Skin, in sort, UiButtonKind.Secondary, UiButton.Resolve(in sort, f.Mouse, pointerDown));
        AuctionRow[] rows = view.Labels.Found;
        for (int i = 0; i < rows.Length && i < contents.Found.Count; i++)
        {
            AuctionEntry entry = contents.Found[i];
            RectangleF line = layout.FoundRow(i);
            bool affordable = entry.Gold <= f.World.LocalPlayerGold;
            ItemRow.Draw(
                f.SpriteBatch, f.Skin, in line, ItemCellState.Of(f.World.Items.Rules, entry.Item), Hovered(line, f.Mouse),
                view.ConfirmBuy == entry.Id);
            MoneyText.DrawSign(f.SpriteBatch, f.Skin, this.PriceAt(in f, in line, rows[i].Gold), diamond: false, affordable);
            if (!entry.Own)
            {
                RectangleF buy = layout.Buy(i);
                UiButton.Draw(
                    f.SpriteBatch, f.Skin, in buy, view.ConfirmBuy == entry.Id ? UiButtonKind.Primary : UiButtonKind.Secondary,
                    UiButton.Resolve(in buy, f.Mouse, pointerDown, affordable));
            }
        }

        UiPager.Draw(f.SpriteBatch, f.Skin, layout.Pager, contents.Page, Pages(contents), f.Mouse, pointerDown);
    }

    public void DrawIcons(in HudWindowFrame f, in AuctionLayout layout, AuctionContents contents)
    {
        for (int i = 0; i < contents.Found.Count && i < AuctionLimits.PageSize; i++)
        {
            ItemRow.DrawIcon(
                f.Geometry, f.Art, layout.FoundRow(i), ItemCellState.Of(f.World.Items.Rules, contents.Found[i].Item), f.AnimTime, f.Quality);
        }
    }

    public void DrawText(in HudWindowFrame f, in AuctionLayout layout, AuctionContents contents, AuctionViewState view, bool pointerDown)
    {
        AuctionLabels labels = view.Labels;
        UiTextField.DrawText(f.SpriteBatch, f.Skin, f.Font, layout.Name, view.Name, GameText.Get("auction.search.name"), magnifier: true);
        UiChip.DrawText(f.SpriteBatch, f.Font, labels.Category, layout.Category, view.Category != AuctionLimits.Any);
        UiChip.DrawText(f.SpriteBatch, f.Font, labels.Tier, layout.Tier, view.Tier != AuctionLimits.Any);
        RectangleF sort = layout.Sort;
        UiButton.DrawLabel(f.SpriteBatch, f.Font, labels.Sort, in sort, UiButton.Resolve(in sort, f.Mouse, pointerDown));
        if (labels.Found.Length == 0)
        {
            AuctionWords.Center(in f, GameText.Get("auction.search.empty"), layout.FoundRow(2), UiPalette.TextMuted);
        }

        for (int i = 0; i < labels.Found.Length && i < contents.Found.Count; i++)
        {
            AuctionEntry entry = contents.Found[i];
            AuctionRow row = labels.Found[i];
            RectangleF line = layout.FoundRow(i);
            ItemRow.DrawText(
                f.SpriteBatch, f.Skin, f.Fonts, in line, ItemCellState.Of(f.World.Items.Rules, entry.Item), row.Item, default,
                line.Width - AuctionLayout.NameRight);
            AuctionWords.Right(in f, row.Amount, line.X + AuctionLayout.AmountRight, line, UiPalette.TextMuted);
            AuctionWords.Left(in f, row.Seller, line.X + AuctionLayout.SellerX, line, UiPalette.TextMuted, UiMetrics.CaptionScale);
            AuctionWords.Left(in f, row.Time, line.X + AuctionLayout.TimeX, line, UiPalette.TextMuted, UiMetrics.CaptionScale);
            MoneyText.DrawText(
                f.SpriteBatch, f.Skin, f.Font, row.Gold, this.PriceAt(in f, in line, row.Gold), diamond: false,
                entry.Gold <= f.World.LocalPlayerGold);
            if (entry.Own)
            {
                AuctionWords.Center(in f, GameText.Get("auction.own"), layout.Buy(i), UiPalette.TextMuted);
            }
            else
            {
                RectangleF buy = layout.Buy(i);
                UiButton.DrawLabel(
                    f.SpriteBatch, f.Font, GameText.Get(view.ConfirmBuy == entry.Id ? "auction.confirm" : "auction.buy"), in buy,
                    UiButton.Resolve(in buy, f.Mouse, pointerDown, entry.Gold <= f.World.LocalPlayerGold));
            }
        }

        UiPager.DrawText(f.SpriteBatch, f.Font, layout.Pager, contents.Page, Pages(contents));
        RectangleF pager = layout.Pager;
        RectangleF total = new(layout.Name.X, pager.Y, pager.X - layout.Name.X, pager.Height);
        AuctionWords.Left(in f, labels.Total, total.X, total, UiPalette.TextMuted);
    }

    private static int Pages(AuctionContents contents) =>
        Math.Max(1, (contents.Total + AuctionLimits.PageSize - 1) / AuctionLimits.PageSize);

    private static bool Hovered(RectangleF rect, Vector2? mouse) => mouse is { } at && rect.Contains(at);

    // The price ends before the Buy button.
    private Vector2 PriceAt(in HudWindowFrame f, in RectangleF line, long gold) =>
        new(MathF.Floor(line.Right - 72f - MoneyText.Measure(f.Skin, f.Font, gold)), line.Y + (line.Height * 0.5f));
}
