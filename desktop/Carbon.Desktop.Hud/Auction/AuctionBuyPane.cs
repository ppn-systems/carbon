// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Auction;

/// <summary>
/// The chosen listing of the search page: who sells it, how long it stays, what all of it and one of it costs, the
/// player's gold and the one button that buys it, off with the shortfall above while there is too little gold.
/// </summary>
internal sealed class AuctionBuyPane
{
    private AuctionEntry? _entry;
    private long _gold = -1;
    private long _shortfall;
    private int _version;
    private ulong _shownId;
    private string _seller = string.Empty;
    private string _time = string.Empty;
    private string _short = string.Empty;

    public void Read(in HudWindowFrame f, AuctionEntry? entry)
    {
        _entry = entry;
        long gold = f.World.LocalPlayerGold;
        int version = GameText.Current.Version;
        if (entry is not { } listing || (listing.Id == _shownId && gold == _gold && version == _version))
        {
            return;
        }

        _shownId = listing.Id;
        _gold = gold;
        _version = version;
        _shortfall = listing.Gold - gold;
        _seller = GameText.Format("auction.seller", new TextArg("name", listing.Seller));
        _time = listing.SecondsLeft > 0
            ? GameText.Format("auction.time_left", new TextArg("time", DurationTextFormatter.Format(listing.SecondsLeft)))
            : string.Empty;
        _short = _shortfall > 0L ? GameText.Format("auction.short", new TextArg("gold", _shortfall)) : string.Empty;
    }

    public void DrawSkin(in HudWindowFrame f, in AuctionLayout layout, AuctionViewState view, bool pointerDown)
    {
        if (_entry is not { } entry)
        {
            return;
        }

        MoneyText.DrawSign(f.SpriteBatch, f.Skin, AuctionPrices.RightOf(in f, Line(in layout, 2), entry.Gold), diamond: false);
        if (entry.Item.Quantity > 1)
        {
            MoneyText.DrawSign(f.SpriteBatch, f.Skin, AuctionPrices.RightOf(in f, Line(in layout, 3), Each(entry)), diamond: false);
        }

        MoneyText.DrawSign(f.SpriteBatch, f.Skin, AuctionPrices.RightOf(in f, Line(in layout, 5), f.World.LocalPlayerGold), diamond: false);
        if (!entry.Own)
        {
            RectangleF buy = layout.PaneButton;
            UiButton.Draw(
                f.SpriteBatch, f.Skin, in buy, view.ConfirmBuy == entry.Id ? UiButtonKind.Primary : UiButtonKind.Secondary,
                State(in f, in buy, entry, pointerDown));
        }
    }

    public void DrawText(in HudWindowFrame f, in AuctionLayout layout, AuctionViewState view, bool pointerDown)
    {
        if (_entry is not { } entry)
        {
            return;
        }

        AuctionWords.Center(in f, _seller, Line(in layout, 0), UiPalette.TextMuted);
        AuctionWords.Center(in f, _time, Line(in layout, 1), UiPalette.TextMuted);
        Amount(in f, Line(in layout, 2), "auction.price", entry.Gold, UiPalette.TextPrimary);
        if (entry.Item.Quantity > 1)
        {
            Amount(in f, Line(in layout, 3), "auction.price_each", Each(entry), UiPalette.TextMuted);
        }

        Amount(in f, Line(in layout, 5), "auction.your_gold", f.World.LocalPlayerGold, UiPalette.TextMuted);
        if (entry.Own)
        {
            AuctionWords.Center(in f, GameText.Get("auction.own"), layout.PaneButton, UiPalette.TextMuted);
            return;
        }

        if (_shortfall > 0L)
        {
            AuctionWords.Center(in f, _short, layout.PaneReason, UiPalette.TextWarm);
        }

        RectangleF buy = layout.PaneButton;
        UiButton.DrawLabel(
            f.SpriteBatch, f.Font, GameText.Get(view.ConfirmBuy == entry.Id ? "auction.confirm" : "auction.buy"), in buy,
            State(in f, in buy, entry, pointerDown));
    }

    private static UiButtonState State(in HudWindowFrame f, in RectangleF buy, AuctionEntry entry, bool pointerDown) =>
        UiButton.Resolve(in buy, f.Mouse, pointerDown, entry.Gold <= f.World.LocalPlayerGold);

    // What one of a stack costs, rounded up so that it never reads cheaper than it is.
    private static long Each(AuctionEntry entry) =>
        entry.Item.Quantity > 1 ? (entry.Gold + entry.Item.Quantity - 1) / entry.Item.Quantity : entry.Gold;

    private static RectangleF Line(in AuctionLayout layout, int line) =>
        new(layout.Stage.X, layout.Stage.Bottom + 36f + (line * 22f), layout.Stage.Width, 20f);

    private static void Amount(in HudWindowFrame f, in RectangleF line, string key, long gold, ColorRgba color)
    {
        AuctionWords.Left(in f, GameText.Get(key), line.X, in line, color);
        MoneyText.DrawText(f.SpriteBatch, f.Skin, f.Font, gold, AuctionPrices.RightOf(in f, in line, gold), diamond: false);
    }
}
