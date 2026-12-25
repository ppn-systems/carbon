// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Auction;

/// <summary>Draws the auction window (ADR-086): the frame, the tabs, the purse and the page of the tab shown.</summary>
internal sealed class AuctionModalWidget
{
    private static readonly string[] s_tabKeys = ["auction.tab.search", "auction.tab.mine", "auction.tab.claims"];

    private readonly UiTabStrip _tabs = new();
    private readonly AuctionSearchPage _search = new();
    private readonly AuctionMinePage _mine = new();
    private readonly AuctionSalePanel _sale = new();
    private readonly AuctionClaimsPage _claims = new();
    private readonly ItemSlot[] _bag = new ItemSlot[PlayerInventoryLayout.TotalCapacity];

    public void Render(in HudWindowFrame f, AuctionContents contents, AuctionViewState view, bool pointerDown)
    {
        ArgumentNullException.ThrowIfNull(contents);
        ArgumentNullException.ThrowIfNull(view);
        AuctionLayout layout = AuctionLayout.For(f.ViewportWidth, f.ViewportHeight);
        f.World.CopyInventorySlots(_bag);
        ItemSlot chosen = AuctionSalePanel.Chosen(view, _bag);
        view.Labels.Refresh(contents, view, f.World, in chosen, f.Font);
        _sale.Read(f.World.Items.Rules, f.Mouse, in layout, contents, view, _bag);

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        UiWindowFrame.Draw(f.SpriteBatch, f.Skin, layout.Window, UiButton.Resolve(layout.Close, f.Mouse, pointerDown));
        _tabs.Draw(f.SpriteBatch, f.Skin, layout.Tabs, AuctionLayout.TabCount, (int)view.Tab, f.AnimTime, f.ReduceMotion);
        MoneyText.DrawSign(f.SpriteBatch, f.Skin, PurseAt(in f, in layout), diamond: false);
        switch (view.Tab)
        {
            case AuctionTab.Search:
                _search.DrawSkin(in f, in layout, contents, view, pointerDown);
                break;
            case AuctionTab.Mine:
                _mine.DrawSkin(in f, in layout, contents, view, pointerDown);
                _sale.DrawSkin(in f, in layout, view, _bag, pointerDown);
                break;
            case AuctionTab.Claims:
            default:
                _claims.DrawSkin(in f, in layout, contents, pointerDown);
                break;
        }

        f.SpriteBatch.End();

        f.Geometry.Begin(f.ScreenProj);
        UiWindowFrame.DrawCloseGlyph(f.Geometry, layout.Window);
        switch (view.Tab)
        {
            case AuctionTab.Search:
                _search.DrawIcons(in f, in layout, contents);
                break;
            case AuctionTab.Mine:
                _mine.DrawIcons(in f, in layout, contents);
                _sale.DrawIcons(in f, in layout, view, _bag);
                break;
            case AuctionTab.Claims:
            default:
                _claims.DrawIcons(in f, in layout, contents);
                break;
        }

        f.Geometry.End();

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        UiWindowFrame.DrawTitle(
            f.SpriteBatch, f.Font, GameText.Get("auction.title"), layout.Window.X + UiMetrics.WindowInset + UiMetrics.Space1,
            layout.Window.Y, layout.Window.Width - 240f);
        MoneyText.DrawText(f.SpriteBatch, f.Skin, f.Font, f.World.LocalPlayerGold, PurseAt(in f, in layout), diamond: false);
        for (int i = 0; i < AuctionLayout.TabCount; i++)
        {
            UiTabStrip.DrawText(f.SpriteBatch, f.Font, GameText.Get(s_tabKeys[i]), layout.Tabs, i, AuctionLayout.TabCount, (int)view.Tab == i);
        }

        switch (view.Tab)
        {
            case AuctionTab.Search:
                _search.DrawText(in f, in layout, contents, view, pointerDown);
                break;
            case AuctionTab.Mine:
                _mine.DrawText(in f, in layout, contents, view, pointerDown);
                _sale.DrawText(in f, in layout, view, _bag, pointerDown);
                break;
            case AuctionTab.Claims:
            default:
                _claims.DrawText(in f, in layout, contents, view, pointerDown);
                break;
        }

        f.SpriteBatch.End();
    }

    // The purse stands in the header, left of the close button.
    private static System.Numerics.Vector2 PurseAt(in HudWindowFrame f, in AuctionLayout layout)
    {
        RectangleF close = layout.Close;
        float width = MoneyText.Measure(f.Skin, f.Font, f.World.LocalPlayerGold);
        return new System.Numerics.Vector2(MathF.Floor(close.X - width - UiMetrics.CardInset), close.Y + (close.Height * 0.5f));
    }
}
