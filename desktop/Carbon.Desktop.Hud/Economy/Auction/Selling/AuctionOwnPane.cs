// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Economy.Auction.Browsing;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Economy.Auction.Selling;

/// <summary>A chosen listing of one's own: its price, the time it stays and the button that takes it down.</summary>
internal sealed class AuctionOwnPane
{
    private ulong _shownId;
    private int _version;
    private int _seconds = -1;
    private string _time = string.Empty;

    public void Read(AuctionEntry entry)
    {
        int version = GameText.Current.Version;
        if (entry.Id == _shownId && entry.SecondsLeft == _seconds && version == _version)
        {
            return;
        }

        _shownId = entry.Id;
        _seconds = entry.SecondsLeft;
        _version = version;
        _time = entry.SecondsLeft > 0
            ? GameText.Format("auction.time_left", new TextArg("time", DurationTextFormatter.Format(entry.SecondsLeft)))
            : string.Empty;
    }

    public static void DrawSkin(in HudWindowFrame f, in AuctionLayout layout, AuctionEntry entry, AuctionViewState view, bool pointerDown)
    {
        MoneyText.DrawSign(f.SpriteBatch, f.Skin, AuctionPrices.RightOf(in f, layout.PaneLine(1), entry.Gold), diamond: false);
        RectangleF cancel = layout.PaneButton;
        UiButton.Draw(
            f.SpriteBatch, f.Skin, in cancel, view.ConfirmCancel == entry.Id ? UiButtonKind.Danger : UiButtonKind.Secondary,
            UiButton.Resolve(in cancel, f.Mouse, pointerDown));
    }

    public void DrawText(in HudWindowFrame f, in AuctionLayout layout, AuctionEntry entry, AuctionViewState view, bool pointerDown)
    {
        AuctionWords.Center(in f, _time, layout.PaneLine(0), UiPalette.TextMuted);
        RectangleF price = layout.PaneLine(1);
        AuctionWords.Left(in f, GameText.Get("auction.price"), price.X, in price, UiPalette.TextPrimary);
        MoneyText.DrawText(f.SpriteBatch, f.Skin, f.Font, entry.Gold, AuctionPrices.RightOf(in f, in price, entry.Gold), diamond: false);
        RectangleF cancel = layout.PaneButton;
        UiButton.DrawLabel(
            f.SpriteBatch, f.Font, GameText.Get(view.ConfirmCancel == entry.Id ? "auction.confirm" : "auction.cancel"), in cancel,
            UiButton.Resolve(in cancel, f.Mouse, pointerDown));
    }
}
