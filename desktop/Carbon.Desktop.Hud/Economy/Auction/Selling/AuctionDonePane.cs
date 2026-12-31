// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Auctions;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Economy.Auction.Browsing;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Economy.Auction.Selling;

/// <summary>The words under a thing just bought or listed: that it is done, where the thing is now, and the price.</summary>
internal static class AuctionDonePane
{
    public static void DrawSkin(in HudWindowFrame f, in AuctionLayout layout, AuctionDone done) =>
        MoneyText.DrawSign(f.SpriteBatch, f.Skin, AuctionPrices.RightOf(in f, layout.PaneLine(2), done.Gold), diamond: false);

    public static void DrawText(in HudWindowFrame f, in AuctionLayout layout, AuctionDone done)
    {
        bool bought = done.Request == AuctionRequestKind.Buy;
        AuctionWords.Center(in f, GameText.Get(bought ? "auction.mark.bought" : "auction.mark.listed"), layout.PaneLine(0), UiPalette.SuccessText);
        AuctionWords.Center(in f, GameText.Get(bought ? "auction.where.bought" : "auction.where.listed"), layout.PaneLine(1), UiPalette.TextMuted);
        RectangleF price = layout.PaneLine(2);
        AuctionWords.Left(in f, GameText.Get("auction.price"), price.X, in price, UiPalette.TextMuted);
        MoneyText.DrawText(f.SpriteBatch, f.Skin, f.Font, done.Gold, AuctionPrices.RightOf(in f, in price, done.Gold), diamond: false);
    }
}
