// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Auction;

/// <summary>The claim box: two columns of compact rows, each with its Claim button.</summary>
internal sealed class AuctionClaimsPage
{
    public void DrawSkin(in HudWindowFrame f, in AuctionLayout layout, AuctionContents contents, bool pointerDown)
    {
        for (int i = 0; i < contents.Claims.Count && i < AuctionLimits.MaxClaimsShown; i++)
        {
            RectangleF line = layout.ClaimRow(i);
            ItemRow.Draw(
                f.SpriteBatch, f.Skin, in line, ItemCellState.Of(f.World.Items.Rules, contents.Claims[i].Item),
                f.Mouse is { } at && line.Contains(at), chosen: false);
            RectangleF claim = layout.Claim(i);
            UiButton.Draw(f.SpriteBatch, f.Skin, in claim, UiButtonKind.Secondary, UiButton.Resolve(in claim, f.Mouse, pointerDown));
        }
    }

    public void DrawIcons(in HudWindowFrame f, in AuctionLayout layout, AuctionContents contents)
    {
        for (int i = 0; i < contents.Claims.Count && i < AuctionLimits.MaxClaimsShown; i++)
        {
            ItemRow.DrawIcon(
                f.Geometry, f.Art, layout.ClaimRow(i), ItemCellState.Of(f.World.Items.Rules, contents.Claims[i].Item),
                f.AnimTime, f.Quality);
        }
    }

    public void DrawText(in HudWindowFrame f, in AuctionLayout layout, AuctionContents contents, AuctionViewState view, bool pointerDown)
    {
        AuctionRow[] rows = view.Labels.Claims;
        if (rows.Length == 0)
        {
            AuctionWords.Center(in f, GameText.Get("auction.claims.empty"), layout.FoundRow(2), UiPalette.TextMuted);
        }

        for (int i = 0; i < rows.Length && i < contents.Claims.Count; i++)
        {
            RectangleF line = layout.ClaimRow(i);
            ItemRow.DrawText(
                f.SpriteBatch, f.Skin, f.Fonts, in line, ItemCellState.Of(f.World.Items.Rules, contents.Claims[i].Item),
                rows[i].Item, default, 72f);
            RectangleF claim = layout.Claim(i);
            UiButton.DrawLabel(
                f.SpriteBatch, f.Font, GameText.Get("auction.claim"), in claim, UiButton.Resolve(in claim, f.Mouse, pointerDown));
        }
    }
}
