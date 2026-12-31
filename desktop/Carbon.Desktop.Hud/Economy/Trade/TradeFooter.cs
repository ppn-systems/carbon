// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Layout;

namespace Carbon.Desktop.Hud.Economy.Trade;

/// <summary>The closing line of a side of the trade: its total, Clear and Buy or Sell, and above them what stands in the way.</summary>
internal static class TradeFooter
{
    public static void DrawSkin(in HudWindowFrame f, in TradeView view, in TradeSide side)
    {
        RectangleF clear = side.Clear;
        UiButton.Draw(f.SpriteBatch, f.Skin, in clear, UiButtonKind.Secondary, ClearState(in view, in side));
        RectangleF action = side.Action;
        UiButton.Draw(f.SpriteBatch, f.Skin, in action, UiButtonKind.Primary, ActionState(in view, in side));
        MoneyText.DrawSign(f.SpriteBatch, f.Skin, new Vector2(SumLeft(in f, in side), Middle(side.Total)), view.Trader.UsesDiamonds, side.Affords(view.Balance));
    }

    public static void DrawText(in HudWindowFrame f, in TradeView view, in TradeSide side)
    {
        float sum = SumLeft(in f, in side);
        if (sum > side.Total.X)
        {
            TradeText.Draw(
                f.SpriteBatch, f.Font, GameText.Get("trade_basket.total"), side.Total.X, TradeText.Top(f.Font, Middle(side.Total)), sum - side.Total.X, UiPalette.TextMuted);
        }

        MoneyText.DrawText(
            f.SpriteBatch, f.Skin, f.Font, side.Sum, new Vector2(sum, Middle(side.Total)), view.Trader.UsesDiamonds, side.Affords(view.Balance));

        RectangleF clear = side.Clear;
        UiButton.DrawLabel(f.SpriteBatch, f.Font, GameText.Get("trade_basket.clear"), in clear, ClearState(in view, in side));
        RectangleF action = side.Action;
        UiButton.DrawLabel(f.SpriteBatch, f.Font, side.ActionLabel, in action, ActionState(in view, in side));

        (string? notice, ColorRgba color) = side.Notice(view.Balance);
        if (notice is not null)
        {
            TradeText.Draw(f.SpriteBatch, f.Font, notice, side.Status.X, side.Status.Y, side.Status.Width, color);
        }
    }

    public static UiButtonState ClearState(in TradeView view, in TradeSide side)
    {
        RectangleF bounds = side.Clear;
        return UiButton.Resolve(in bounds, view.Mouse, view.PointerDown, TradeWindowRules.CanClear(side.Lines));
    }

    public static UiButtonState ActionState(in TradeView view, in TradeSide side)
    {
        RectangleF bounds = side.Action;
        return UiButton.Resolve(
            in bounds, view.Mouse, view.PointerDown, TradeWindowRules.CanCommit(side.Lines, side.IsPending, side.IsBuy, side.Sum, view.Balance));
    }

    private static float Middle(RectangleF rect) => rect.Y + (rect.Height * 0.5f);

    // A sum so long that "Total" would not fit beside it takes the whole box.
    private static float SumLeft(in HudWindowFrame f, in TradeSide side)
    {
        float word = f.Font.MeasureString(GameText.Get("trade_basket.total"), TextLayoutOptions.Default, UiMetrics.CaptionScale).Width + UiMetrics.Space2;
        return word + MoneyText.Measure(f.Skin, f.Font, side.Sum) <= side.Total.Width ? MathF.Floor(side.Total.X + word) : side.Total.X;
    }
}
