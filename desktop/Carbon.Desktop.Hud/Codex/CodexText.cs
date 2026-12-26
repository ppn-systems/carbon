// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Codex;

/// <summary>The few ways the codex pages set a line of text.</summary>
internal static class CodexText
{
    public static void At(SpriteBatch spriteBatch, BitmapFont font, ReadOnlySpan<char> text, float x, float y, float width, ColorRgba color, float scale = UiMetrics.BodyScale) =>
        UiText.DrawTruncatedOutlinedString(
            spriteBatch, font, text, new Vector2(MathF.Floor(x), MathF.Floor(y)), width, color, UiPalette.TextOutline, scale);

    /// <summary>A line at the left of <paramref name="box"/>, centred on its height.</summary>
    public static void Middle(SpriteBatch spriteBatch, BitmapFont font, ReadOnlySpan<char> text, in RectangleF box, ColorRgba color, float scale = UiMetrics.BodyScale) =>
        At(spriteBatch, font, text, box.X, box.Y + ((box.Height - (font.LineHeight * scale)) * 0.5f), box.Width, color, scale);

    /// <summary>A number at the right end of <paramref name="box"/>, centred on its height.</summary>
    public static void Count(SpriteBatch spriteBatch, BitmapFont font, long value, in RectangleF box, ColorRgba color, float scale = UiMetrics.CaptionScale)
    {
        Span<char> text = stackalloc char[NumberText.MaxLength];
        int length = GameText.Numbers.Quantity(value, text);
        float width = font.MeasureString(text[..length], TextLayoutOptions.Default, scale).Width;
        At(spriteBatch, font, text[..length], box.Right - width, box.Y + ((box.Height - (font.LineHeight * scale)) * 0.5f), width + 1f, color, scale);
    }

    /// <summary>Wrapped text from the top left corner of <paramref name="x"/>, <paramref name="y"/>.</summary>
    public static void Wrapped(SpriteBatch spriteBatch, BitmapFont font, string text, float x, float y, float width, ColorRgba color, float scale = UiMetrics.BodyScale)
    {
        TextLayoutOptions wrap = new(width, wordWrap: true);
        spriteBatch.DrawOutlinedString(font, text, new Vector2(MathF.Floor(x), MathF.Floor(y)), in wrap, color, UiPalette.TextOutline, 1, scale);
    }
}
