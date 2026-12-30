// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Crafting.Recipes;

/// <summary>The words of a button that says its own price: the action, then the gold it takes.</summary>
internal static class PriceLabel
{
    public static void Draw(
        SpriteBatch spriteBatch,
        UiGlyphQueue signs,
        NineSliceUiSkin skin,
        BitmapFont font,
        string action,
        long price,
        bool affordable,
        in RectangleF button,
        UiButtonState state)
    {
        ArgumentNullException.ThrowIfNull(font);
        ArgumentNullException.ThrowIfNull(action);
        if (price <= 0)
        {
            UiButton.DrawLabel(spriteBatch, font, action, in button, state);
            return;
        }

        RectangleF label = UiButton.LabelRect(in button, state);
        float words = font.MeasureString(action, TextLayoutOptions.Default, UiMetrics.BodyScale).Width;
        float money = MoneyText.Measure(skin, font, price);
        float left = MathF.Floor(label.X + ((label.Width - words - UiMetrics.Space2 - money) * 0.5f));
        float textY = MathF.Floor(label.Y + ((label.Height - (font.LineHeight * UiMetrics.BodyScale)) * 0.5f));
        spriteBatch.DrawOutlinedString(font, action, new Vector2(left, textY), UiButton.TextColor(state), UiPalette.TextOutline, UiMetrics.BodyScale);
        Vector2 at = new(MathF.Floor(left + words + UiMetrics.Space2), MathF.Floor(label.Y + (label.Height * 0.5f)));
        MoneyText.QueueSign(signs, skin, at, diamond: false, affordable);
        MoneyText.DrawText(spriteBatch, skin, font, price, at, diamond: false, affordable);
    }
}
