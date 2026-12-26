// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Ui.Controls;

/// <summary>A price: a pixel coin or diamond and a number like 28,099 (28.099 in Vietnamese). A price the player cannot pay is dimmed.</summary>
internal static class MoneyText
{
    private const float SignGap = 4f;

    private static readonly ColorRgba s_dimmed = new(152, 163, 180, 160);

    public static ColorRgba Color(bool diamond, bool affordable) =>
        !affordable ? s_dimmed : diamond ? UiPalette.DiamondText : UiPalette.GoldText;

    public static float Measure(NineSliceUiSkin skin, BitmapFont font, long value, float scale = UiMetrics.BodyScale)
    {
        ArgumentNullException.ThrowIfNull(skin);
        ArgumentNullException.ThrowIfNull(font);
        Span<char> buffer = stackalloc char[NumberText.MaxLength];
        ReadOnlySpan<char> price = buffer[..GameText.Numbers.Quantity(value, buffer)];
        return UiPixelGlyphs.Side(skin.PixelScale) + SignGap + font.MeasureString(price, TextLayoutOptions.Default, scale).Width;
    }

    /// <summary>Draws the sign at the left of the price in a skin pass.</summary>
    public static void DrawSign(SpriteBatch spriteBatch, NineSliceUiSkin skin, Vector2 leftMiddle, bool diamond, bool affordable = true)
    {
        ArgumentNullException.ThrowIfNull(skin);
        UiPixelGlyphs.Draw(
            spriteBatch,
            skin,
            diamond ? UiPixelGlyph.Diamond : UiPixelGlyph.Coin,
            new Vector2(leftMiddle.X + (UiPixelGlyphs.Side(skin.PixelScale) * 0.5f), leftMiddle.Y),
            Color(diamond, affordable));
    }

    /// <summary>Keeps the sign for after a text pass that writes the price.</summary>
    public static void QueueSign(UiGlyphQueue signs, NineSliceUiSkin skin, Vector2 leftMiddle, bool diamond, bool affordable = true)
    {
        ArgumentNullException.ThrowIfNull(signs);
        ArgumentNullException.ThrowIfNull(skin);
        signs.Add(
            diamond ? UiPixelGlyph.Diamond : UiPixelGlyph.Coin,
            new Vector2(leftMiddle.X + (UiPixelGlyphs.Side(skin.PixelScale) * 0.5f), leftMiddle.Y),
            Color(diamond, affordable));
    }

    /// <summary>Draws the number right of the sign in a text pass.</summary>
    public static void DrawText(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        BitmapFont font,
        long value,
        Vector2 leftMiddle,
        bool diamond,
        bool affordable = true,
        float scale = UiMetrics.BodyScale)
    {
        ArgumentNullException.ThrowIfNull(skin);
        ArgumentNullException.ThrowIfNull(font);
        Span<char> buffer = stackalloc char[NumberText.MaxLength];
        ReadOnlySpan<char> price = buffer[..GameText.Numbers.Quantity(value, buffer)];
        Vector2 at = new(
            MathF.Floor(leftMiddle.X + UiPixelGlyphs.Side(skin.PixelScale) + SignGap),
            MathF.Floor(leftMiddle.Y - (font.LineHeight * scale * 0.5f)));
        spriteBatch.DrawOutlinedString(font, price, at, Color(diamond, affordable), UiPalette.TextOutline, 1, scale);
    }
}
