// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Economy.Auction.Browsing;

/// <summary>
/// The chosen listing of the search page: who sells it, how long it stays, what all of it and one of it costs, the
/// player's gold and the one button that buys it, off with the shortfall above while there is too little gold.
/// </summary>
internal sealed class AuctionBuyPane
{
    private readonly IWorldEconomyView _economy;

    internal AuctionBuyPane(IWorldEconomyView economy) => _economy = economy;

    private AuctionEntry? _entry;
    private long _gold = -1;
    private long _shortfall;
    private int _version;
    private int _seconds = -1;
    private ulong _shownId;
    private string _seller = string.Empty;
    private string _time = string.Empty;
    private string _short = string.Empty;

    public void Read(AuctionEntry? entry)
    {
        _entry = entry;
        long gold = _economy.LocalPlayerGold;
        int version = GameText.Current.Version;
        if (entry is not { } listing || (listing.Id == _shownId && listing.SecondsLeft == _seconds && gold == _gold && version == _version))
        {
            return;
        }

        _shownId = listing.Id;
        _seconds = listing.SecondsLeft;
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

        MoneyText.DrawSign(f.SpriteBatch, f.Skin, AuctionPrices.RightOf(in f, layout.PaneLine(2), entry.Gold), diamond: false);
        if (entry.Item.Quantity > 1)
        {
            MoneyText.DrawSign(f.SpriteBatch, f.Skin, AuctionPrices.RightOf(in f, layout.PaneLine(3), Each(entry)), diamond: false);
        }

        RectangleF own = OwnGold(in layout, entry);
        f.Skin.DrawFill(f.SpriteBatch, new RectangleF(own.X, own.Y - 5f, own.Width, 1f), UiPalette.Hairline);
        MoneyText.DrawSign(f.SpriteBatch, f.Skin, AuctionPrices.RightOf(in f, in own, _economy.LocalPlayerGold), diamond: false);
        if (!entry.Own)
        {
            RectangleF buy = layout.PaneButton;
            UiButton.Draw(
                f.SpriteBatch, f.Skin, in buy, view.ConfirmBuy == entry.Id ? UiButtonKind.Primary : UiButtonKind.Secondary,
                this.State(in f, in buy, entry, pointerDown));
        }
    }

    public void DrawText(in HudWindowFrame f, in AuctionLayout layout, AuctionViewState view, bool pointerDown)
    {
        if (_entry is not { } entry)
        {
            return;
        }

        AuctionWords.Center(in f, _seller, layout.PaneLine(0), UiPalette.TextMuted);
        AuctionWords.Center(in f, _time, layout.PaneLine(1), UiPalette.TextMuted);
        Amount(in f, layout.PaneLine(2), "auction.price", entry.Gold, UiPalette.TextPrimary);
        if (entry.Item.Quantity > 1)
        {
            Amount(in f, layout.PaneLine(3), "auction.price_each", Each(entry), UiPalette.TextMuted);
        }

        Amount(in f, OwnGold(in layout, entry), "auction.your_gold", _economy.LocalPlayerGold, UiPalette.TextMuted);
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
            this.State(in f, in buy, entry, pointerDown));
    }

    private UiButtonState State(in HudWindowFrame f, in RectangleF buy, AuctionEntry entry, bool pointerDown) =>
        UiButton.Resolve(in buy, f.Mouse, pointerDown, entry.Gold <= _economy.LocalPlayerGold);

    // What one of a stack costs, rounded up so that it never reads cheaper than it is.
    private static long Each(AuctionEntry entry) =>
        entry.Item.Quantity > 1 ? (entry.Gold + entry.Item.Quantity - 1) / entry.Item.Quantity : entry.Gold;

    // Under a thin line, right after the price: a single thing has no price for one, and leaves no hole.
    private static RectangleF OwnGold(in AuctionLayout layout, AuctionEntry entry)
    {
        RectangleF line = layout.PaneLine(entry.Item.Quantity > 1 ? 4 : 3);
        return line with { Y = line.Y + 8f };
    }

    private static void Amount(in HudWindowFrame f, in RectangleF line, string key, long gold, ColorRgba color)
    {
        AuctionWords.Left(in f, GameText.Get(key), line.X, in line, color);
        MoneyText.DrawText(f.SpriteBatch, f.Skin, f.Font, gold, AuctionPrices.RightOf(in f, in line, gold), diamond: false);
    }
}
