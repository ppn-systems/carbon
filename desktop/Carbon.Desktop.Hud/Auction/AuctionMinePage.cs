// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Auction;

/// <summary>The upper half of "My listings": a row for each listing with its Cancel button.</summary>
internal sealed class AuctionMinePage
{
    public void DrawSkin(in HudWindowFrame f, in AuctionLayout layout, AuctionContents contents, AuctionViewState view, bool pointerDown)
    {
        AuctionRow[] rows = view.Labels.Mine;
        for (int i = 0; i < rows.Length && i < contents.Mine.Count; i++)
        {
            AuctionEntry entry = contents.Mine[i];
            RectangleF line = layout.MineRow(i);
            ItemRow.Draw(
                f.SpriteBatch, f.Skin, in line, ItemCellState.Of(f.World.Items.Rules, entry.Item),
                f.Mouse is { } at && line.Contains(at), chosen: false);
            MoneyText.DrawSign(f.SpriteBatch, f.Skin, PriceAt(in f, in line, rows[i].Gold), diamond: false);
            RectangleF cancel = layout.Cancel(i);
            UiButton.Draw(
                f.SpriteBatch, f.Skin, in cancel, view.ConfirmCancel == entry.Id ? UiButtonKind.Danger : UiButtonKind.Secondary,
                UiButton.Resolve(in cancel, f.Mouse, pointerDown));
        }
    }

    public void DrawIcons(in HudWindowFrame f, in AuctionLayout layout, AuctionContents contents)
    {
        for (int i = 0; i < contents.Mine.Count && i < AuctionLayout.MineRows; i++)
        {
            ItemRow.DrawIcon(
                f.Geometry, f.Art, layout.MineRow(i), ItemCellState.Of(f.World.Items.Rules, contents.Mine[i].Item), f.AnimTime, f.Quality);
        }
    }

    public void DrawText(in HudWindowFrame f, in AuctionLayout layout, AuctionContents contents, AuctionViewState view, bool pointerDown)
    {
        RectangleF caption = layout.MineCaption;
        AuctionWords.Left(in f, view.Labels.MineHeader, caption.X, caption, UiPalette.TextMuted);
        AuctionRow[] rows = view.Labels.Mine;
        for (int i = 0; i < rows.Length && i < contents.Mine.Count; i++)
        {
            AuctionEntry entry = contents.Mine[i];
            AuctionRow row = rows[i];
            RectangleF line = layout.MineRow(i);
            ItemRow.DrawText(
                f.SpriteBatch, f.Skin, f.Fonts, in line, ItemCellState.Of(f.World.Items.Rules, entry.Item), row.Item, default,
                line.Width - AuctionLayout.NameRight);
            AuctionWords.Right(in f, row.Amount, line.X + AuctionLayout.AmountRight, line, UiPalette.TextMuted);
            AuctionWords.Left(in f, row.Time, line.X + AuctionLayout.MineTimeX, line, UiPalette.TextMuted);
            MoneyText.DrawText(f.SpriteBatch, f.Skin, f.Font, row.Gold, PriceAt(in f, in line, row.Gold), diamond: false);
            RectangleF cancel = layout.Cancel(i);
            UiButton.DrawLabel(
                f.SpriteBatch, f.Font, GameText.Get(view.ConfirmCancel == entry.Id ? "auction.confirm" : "auction.cancel"), in cancel,
                UiButton.Resolve(in cancel, f.Mouse, pointerDown));
        }
    }

    // The price ends before the Cancel button.
    private static Vector2 PriceAt(in HudWindowFrame f, in RectangleF line, long gold) =>
        new(System.MathF.Floor(line.Right - 92f - MoneyText.Measure(f.Skin, f.Font, gold)), line.Y + (line.Height * 0.5f));
}
