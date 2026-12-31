// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Ports;
using System;
using System.Numerics;
using Carbon.Contracts.Items.Auctions;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Economy.Auction.Browsing;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Economy.Auction.Selling;

/// <summary>The claim box: two columns of rows that scroll, each with its Claim button.</summary>
internal sealed class AuctionClaimsPage
{
    private readonly IWorldInventoryView _inventory;

    internal AuctionClaimsPage(IWorldInventoryView inventory) => _inventory = inventory;

    public void DrawSkin(in HudWindowFrame f, in AuctionLayout layout, AuctionContents contents, AuctionViewState view, bool pointerDown)
    {
        view.ClaimRows.Resize((contents.Claims.Count + 1) / 2, AuctionLayout.ClaimsInView / 2);
        int first = view.ClaimRows.First * 2;
        for (int place = 0; place < Shown(contents, first); place++)
        {
            RectangleF line = layout.Claim(place);
            ItemRow.Draw(
                f.SpriteBatch, f.Skin, in line, ItemCellState.Of(_inventory.Items.Rules, contents.Claims[first + place].Item),
                f.Mouse is { } at && line.Contains(at), chosen: false);
            if (contents.Claims[first + place].Item.IsEmpty)
            {
                // Money has no thing to show: its cell carries the coin.
                RectangleF cell = ItemRow.CellRect(in line);
                MoneyText.DrawSign(f.SpriteBatch, f.Skin, new Vector2(cell.X + 12f, cell.Center.Y), diamond: false);
            }

            RectangleF claim = layout.ClaimButton(place);
            UiButton.Draw(f.SpriteBatch, f.Skin, in claim, UiButtonKind.Secondary, UiButton.Resolve(in claim, f.Mouse, pointerDown));
        }

        view.ClaimBar.Draw(f.SpriteBatch, f.Skin, layout.ClaimTrack, view.ClaimRows, f.Mouse, pointerDown);
    }

    public void DrawIcons(in HudWindowFrame f, in AuctionLayout layout, AuctionContents contents, AuctionViewState view)
    {
        int first = view.ClaimRows.First * 2;
        for (int place = 0; place < Shown(contents, first); place++)
        {
            ItemRow.DrawIcon(
                f.Geometry, f.Art, layout.Claim(place), ItemCellState.Of(_inventory.Items.Rules, contents.Claims[first + place].Item),
                f.AnimTime, f.Quality);
        }
    }

    public void DrawText(in HudWindowFrame f, in AuctionLayout layout, AuctionContents contents, AuctionViewState view, bool pointerDown)
    {
        AuctionRow[] rows = view.Labels.Claims;
        if (rows.Length == 0)
        {
            RectangleF empty = layout.Claim(8) with { Width = layout.Tabs.Width };
            AuctionWords.Center(in f, GameText.Get("auction.claims.empty"), in empty, UiPalette.TextMuted);
        }

        int first = view.ClaimRows.First * 2;
        for (int place = 0; place < Shown(contents, first) && first + place < rows.Length; place++)
        {
            RectangleF line = layout.Claim(place);
            AuctionRow row = rows[first + place];
            ItemRow.DrawText(
                f.SpriteBatch, f.Skin, f.Fonts, in line, ItemCellState.Of(_inventory.Items.Rules, contents.Claims[first + place].Item),
                row.Title, row.Second, line.Right - layout.ClaimButton(place).X);
            RectangleF claim = layout.ClaimButton(place);
            UiButton.DrawLabel(
                f.SpriteBatch, f.Font, GameText.Get("auction.claim"), in claim, UiButton.Resolve(in claim, f.Mouse, pointerDown));
        }
    }

    // How many rows' places have an entry from the first in view.
    private static int Shown(AuctionContents contents, int first) =>
        Math.Clamp(Math.Min(contents.Claims.Count, AuctionLimits.MaxClaimsShown) - first, 0, AuctionLayout.ClaimsInView);
}
