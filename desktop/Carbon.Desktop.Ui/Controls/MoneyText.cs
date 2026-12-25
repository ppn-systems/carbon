// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Ui.Controls;

/// <summary>A price: a pixel coin or diamond and a number like 28,099. A price the player cannot pay is dimmed.</summary>
internal static class MoneyText
{
    private const float SignGap = 4f;

    private static readonly ColorRgba s_dimmed = new(152, 163, 180, 160);

    public static ColorRgba Color(bool diamond, bool affordable) =>
        !affordable ? s_dimmed : diamond ? UiPalette.DiamondText : UiPalette.GoldText;

    /// <summary>Formats <paramref name="value"/> as 28,099 into <paramref name="buffer"/>; 32 letters fit any long.</summary>
    public static ReadOnlySpan<char> Format(long value, Span<char> buffer) =>
        value.TryFormat(buffer, out int written, "N0", CultureInfo.InvariantCulture) ? buffer[..written] : [];

    public static float Measure(NineSliceUiSkin skin, BitmapFont font, long value, float scale = UiMetrics.BodyScale)
    {
        ArgumentNullException.ThrowIfNull(skin);
        ArgumentNullException.ThrowIfNull(font);
        Span<char> buffer = stackalloc char[32];
        return UiPixelGlyphs.Side(skin.PixelScale) + SignGap + font.MeasureString(Format(value, buffer), TextLayoutOptions.Default, scale).Width;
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
        Span<char> buffer = stackalloc char[32];
        Vector2 at = new(
            MathF.Floor(leftMiddle.X + UiPixelGlyphs.Side(skin.PixelScale) + SignGap),
            MathF.Floor(leftMiddle.Y - (font.LineHeight * scale * 0.5f)));
        spriteBatch.DrawOutlinedString(font, Format(value, buffer), at, Color(diamond, affordable), UiPalette.TextOutline, 1, scale);
    }
}
