// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Ui.Controls;

/// <summary>A key or a click as a small cap, as wide as its text.</summary>
internal static class UiKeyCap
{
    public const float Height = 16f;

    private const float SidePad = 5f;

    private static readonly ColorRgba s_fill = new(255, 255, 255, 26);

    /// <summary>Gets the width of the cap of <paramref name="key"/>.</summary>
    public static float Measure(BitmapFont font, ReadOnlySpan<char> key)
    {
        ArgumentNullException.ThrowIfNull(font);
        return MathF.Max(Height, MathF.Ceiling(font.MeasureString(key, TextLayoutOptions.Default, UiMetrics.CaptionScale).Width + (SidePad * 2f)));
    }

    /// <summary>Draws the cap in a skin pass.</summary>
    public static void Draw(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF bounds, float alpha = 1f)
    {
        ArgumentNullException.ThrowIfNull(skin);
        skin.DrawFill(spriteBatch, in bounds, s_fill.WithAlphaFactor(alpha));
    }

    /// <summary>Draws the key in a text pass.</summary>
    public static void DrawText(SpriteBatch spriteBatch, BitmapFont font, ReadOnlySpan<char> key, in RectangleF bounds, float alpha = 1f)
    {
        ArgumentNullException.ThrowIfNull(font);
        float width = font.MeasureString(key, TextLayoutOptions.Default, UiMetrics.CaptionScale).Width;
        Vector2 at = new(
            MathF.Floor(bounds.X + ((bounds.Width - width) * 0.5f)),
            MathF.Floor(bounds.Y + ((bounds.Height - (font.LineHeight * UiMetrics.CaptionScale)) * 0.5f)));
        spriteBatch.DrawOutlinedString(font, key, at, UiPalette.TextWarm.WithAlphaFactor(alpha), UiPalette.TextOutline.WithAlphaFactor(alpha), 1, UiMetrics.CaptionScale);
    }
}
