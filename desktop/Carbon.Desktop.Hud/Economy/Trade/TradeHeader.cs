// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items.Traders;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Layout;

namespace Carbon.Desktop.Hud.Economy.Trade;

/// <summary>The top line of the trader window: its frame, the trader's name, the purse and the blacksmith's buttons.</summary>
internal sealed class TradeHeader
{
    private const float TitleWidth = 324f;

    public void DrawSkin(in HudWindowFrame f, in TradeView view)
    {
        TradeModalLayout layout = view.Layout;
        UiWindowFrame.Draw(f.SpriteBatch, f.Skin, layout.Window, UiButton.Resolve(layout.Close, view.Mouse, view.PointerDown));
        if (TradeWindowRules.ShowsRepair(view.Trader))
        {
            DrawButton(in f, in view, layout.Repair(view.Trader.CanRepair));
        }

        if (view.Trader.CanRepair)
        {
            DrawButton(in f, in view, layout.Enhance);
        }

        RectangleF wallet = Wallet(in view);
        MoneyText.DrawSign(f.SpriteBatch, f.Skin, new Vector2(Price(in f, in view, wallet), wallet.Y + (wallet.Height * 0.5f)), view.Trader.UsesDiamonds);
    }

    public void DrawText(in HudWindowFrame f, in TradeView view)
    {
        TradeModalLayout layout = view.Layout;
        float left = layout.Window.X + UiMetrics.WindowInset + UiMetrics.Space1;
        UiWindowFrame.DrawTitle(f.SpriteBatch, f.Font, TradeModalWidget.Title(view.Trader.Kind), left, layout.Window.Y, TitleWidth);

        RectangleF wallet = Wallet(in view);
        float price = Price(in f, in view, wallet);
        float middle = wallet.Y + (wallet.Height * 0.5f);
        MoneyText.DrawText(f.SpriteBatch, f.Skin, f.Font, view.Balance, new Vector2(price, middle), view.Trader.UsesDiamonds);
        string have = GameText.Get("trade.you_have");
        float width = f.Font.MeasureString(have, TextLayoutOptions.Default, UiMetrics.CaptionScale).Width;
        TradeText.Draw(f.SpriteBatch, f.Font, have, price - UiMetrics.Space2 - width, TradeText.Top(f.Font, middle), width + 1f, UiPalette.TextMuted);

        if (TradeWindowRules.ShowsRepair(view.Trader))
        {
            RectangleF repair = layout.Repair(view.Trader.CanRepair);
            DrawLabel(in f, in view, GameText.Get(view.Trader.Kind == TraderKind.ScrollMerchant ? "skill_master.open_btn" : "trade.repair"), in repair);
        }

        if (view.Trader.CanRepair)
        {
            RectangleF enhance = layout.Enhance;
            DrawLabel(in f, in view, GameText.Get("trade.enhance"), in enhance);
        }
    }

    private static RectangleF Wallet(in TradeView view)
    {
        TradeModalLayout layout = view.Layout;
        float buttons = TradeWindowRules.ShowsRepair(view.Trader) ? layout.Repair(view.Trader.CanRepair).X : layout.Close.X;
        return layout.Wallet(buttons);
    }

    private static float Price(in HudWindowFrame f, in TradeView view, in RectangleF wallet) =>
        MathF.Floor(wallet.Right - MoneyText.Measure(f.Skin, f.Font, view.Balance));

    private static void DrawButton(in HudWindowFrame f, in TradeView view, RectangleF bounds) =>
        UiButton.Draw(f.SpriteBatch, f.Skin, in bounds, UiButtonKind.Secondary, UiButton.Resolve(in bounds, view.Mouse, view.PointerDown));

    private static void DrawLabel(in HudWindowFrame f, in TradeView view, string label, in RectangleF bounds) =>
        UiButton.DrawLabel(f.SpriteBatch, f.Font, label, in bounds, UiButton.Resolve(in bounds, view.Mouse, view.PointerDown));
}
