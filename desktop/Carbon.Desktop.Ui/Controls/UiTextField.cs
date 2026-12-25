// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Ui.Controls;

/// <summary>Draws a <see cref="TextFieldBuffer"/>: a dark box with an ember foot while focused and a caret at the text's end.</summary>
internal static class UiTextField
{
    public const float Height = 28f;

    private const float Inset = 8f;
    private const float FootHeight = 2f;
    private const float CaretWidth = 2f;
    private const float IconRoom = 18f;

    private static readonly ColorRgba s_fill = new(6, 8, 12, 200);
    private static readonly ColorRgba s_hover = new(14, 18, 28, 220);

    /// <summary>Gets the cross that empties a field that holds text.</summary>
    public static RectangleF ClearRect(in RectangleF bounds) => new(bounds.Right - bounds.Height, bounds.Y, bounds.Height, bounds.Height);

    /// <summary>Draws the box, its signs and the caret in a skin pass.</summary>
    public static void Draw(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        BitmapFont font,
        in RectangleF bounds,
        TextFieldBuffer field,
        bool hover,
        bool magnifier = false,
        bool clearable = false)
    {
        ArgumentNullException.ThrowIfNull(skin);
        ArgumentNullException.ThrowIfNull(field);
        skin.ControlSink?.Add(bounds);
        skin.DrawFill(spriteBatch, in bounds, hover && !field.IsFocused ? s_hover : s_fill);
        if (field.IsFocused)
        {
            skin.DrawEdge(spriteBatch, in bounds, UiSide.Bottom, FootHeight, UiPalette.Ember);
        }

        float middle = bounds.Y + (bounds.Height * 0.5f);
        if (magnifier)
        {
            UiPixelGlyphs.Draw(spriteBatch, skin, UiPixelGlyph.Magnifier, new Vector2(bounds.X + Inset + 5f, middle), UiPalette.TextMuted);
        }

        if (clearable && field.Text.Length > 0)
        {
            RectangleF clear = ClearRect(in bounds);
            UiPixelGlyphs.Draw(spriteBatch, skin, UiPixelGlyph.Cross, new Vector2(clear.X + (clear.Width * 0.5f), middle), UiPalette.TextMuted);
        }

        if (!field.CaretShows)
        {
            return;
        }

        RectangleF area = TextArea(in bounds, magnifier, clearable);
        ReadOnlySpan<char> visible = Tail(font, field.Text, area.Width - CaretWidth);
        float width = visible.IsEmpty ? 0f : font.MeasureString(visible, TextLayoutOptions.Default, UiMetrics.BodyScale).Width;
        float height = MathF.Round(font.LineHeight * UiMetrics.BodyScale);
        skin.DrawFill(spriteBatch, new RectangleF(MathF.Floor(area.X + width + 1f), MathF.Round(middle - (height * 0.5f)), CaretWidth, height), UiPalette.Ember);
    }

    /// <summary>Draws the text, or the placeholder of an empty field, in a text pass.</summary>
    public static void DrawText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        in RectangleF bounds,
        TextFieldBuffer field,
        string placeholder,
        bool magnifier = false,
        bool clearable = false)
    {
        ArgumentNullException.ThrowIfNull(font);
        ArgumentNullException.ThrowIfNull(field);
        RectangleF area = TextArea(in bounds, magnifier, clearable);
        Vector2 at = new(area.X, MathF.Floor(bounds.Y + ((bounds.Height - (font.LineHeight * UiMetrics.BodyScale)) * 0.5f)));
        if (field.Text.Length > 0 && field.IsFocused)
        {
            // While typing the end of a long text shows.
            spriteBatch.DrawOutlinedString(font, Tail(font, field.Text, area.Width - CaretWidth), at, UiPalette.TextPrimary, UiPalette.TextOutline, 1, UiMetrics.BodyScale);
            return;
        }

        NineSliceUiSkin.DrawTruncatedOutlinedString(
            spriteBatch,
            font,
            field.Text.Length > 0 ? field.Text : placeholder,
            at,
            area.Width,
            field.Text.Length > 0 ? UiPalette.TextPrimary : UiPalette.TextMuted,
            UiPalette.TextOutline,
            UiMetrics.BodyScale);
    }

    private static RectangleF TextArea(in RectangleF bounds, bool magnifier, bool clearable)
    {
        float left = bounds.X + Inset + (magnifier ? IconRoom : 0f);
        float right = bounds.Right - (clearable ? bounds.Height : Inset);
        return new RectangleF(left, bounds.Y, MathF.Max(8f, right - left), bounds.Height);
    }

    private static ReadOnlySpan<char> Tail(BitmapFont font, ReadOnlySpan<char> text, float maxWidth)
    {
        int start = 0;
        while (start < text.Length && font.MeasureString(text[start..], TextLayoutOptions.Default, UiMetrics.BodyScale).Width > maxWidth)
        {
            start += char.IsHighSurrogate(text[start]) && start + 1 < text.Length ? 2 : 1;
        }

        return text[start..];
    }
}
