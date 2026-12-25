// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Ui.Controls;

/// <summary>Arrow, "2 / 7", arrow.</summary>
internal static class UiPager
{
    public const float Height = 26f;

    /// <summary>Gets the button that goes back.</summary>
    public static RectangleF PreviousRect(in RectangleF bounds) => new(bounds.X, bounds.Y, Height, Height);

    /// <summary>Gets the button that goes on.</summary>
    public static RectangleF NextRect(in RectangleF bounds) => new(bounds.Right - Height, bounds.Y, Height, Height);

    /// <summary>Gets -1 or +1 for a click on an arrow that can still move, else 0.</summary>
    public static int HitTest(in RectangleF bounds, Vector2 point, int page, int pages) =>
        page > 0 && PreviousRect(in bounds).Contains(point) ? -1
        : page < pages - 1 && NextRect(in bounds).Contains(point) ? 1
        : 0;

    /// <summary>Draws both arrows in a skin pass.</summary>
    public static void Draw(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF bounds, int page, int pages, Vector2? mouse, bool pointerDown)
    {
        DrawArrow(spriteBatch, skin, PreviousRect(in bounds), UiPixelGlyph.ArrowLeft, page > 0, mouse, pointerDown);
        DrawArrow(spriteBatch, skin, NextRect(in bounds), UiPixelGlyph.ArrowRight, page < pages - 1, mouse, pointerDown);
    }

    /// <summary>Draws the page number in a text pass.</summary>
    public static void DrawText(SpriteBatch spriteBatch, BitmapFont font, in RectangleF bounds, int page, int pages)
    {
        Span<char> text = stackalloc char[24];
        _ = (page + 1).TryFormat(text, out int length, default, CultureInfo.InvariantCulture);
        " / ".CopyTo(text[length..]);
        length += 3;
        _ = Math.Max(1, pages).TryFormat(text[length..], out int digits, default, CultureInfo.InvariantCulture);
        NineSliceUiSkin.DrawCenteredTruncatedText(
            spriteBatch, font, text[..(length + digits)], in bounds, bounds.Width - (Height * 2f), UiPalette.TextPrimary, UiPalette.TextOutline, UiMetrics.BodyScale);
    }

    private static void DrawArrow(SpriteBatch spriteBatch, NineSliceUiSkin skin, RectangleF rect, UiPixelGlyph glyph, bool enabled, Vector2? mouse, bool pointerDown)
    {
        UiButtonState state = UiButton.Resolve(in rect, mouse, pointerDown, enabled);
        UiButton.Draw(spriteBatch, skin, in rect, UiButtonKind.Secondary, state);
        UiPixelGlyphs.Draw(spriteBatch, skin, glyph, new Vector2(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f)), UiButton.TextColor(state));
    }
}
