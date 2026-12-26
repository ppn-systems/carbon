// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Social.Guild;

/// <summary>A notice on four lines of the small font; what does not fit ends in dots on the last one.</summary>
internal static class NoticeLines
{
    public const int Count = 4;
    public const float Pitch = 14.5f;

    /// <summary>Draws <paramref name="text"/> from the top of <paramref name="bounds"/>.</summary>
    /// <returns><see langword="true"/> when part of it was cut.</returns>
    public static bool Draw(SpriteBatch spriteBatch, BitmapFont font, string text, in RectangleF bounds, ColorRgba color)
    {
        ReadOnlySpan<char> rest = text;
        for (int line = 0; line < Count && !rest.IsEmpty; line++)
        {
            bool last = line == Count - 1;
            int length = last ? rest.Length : Break(font, rest, bounds.Width);
            SocialControls.Line(
                spriteBatch, font, rest[..length], bounds.X, bounds.Y + (line * Pitch), bounds.Width, color, UiMetrics.CaptionScale);
            if (last)
            {
                return Width(font, rest) > bounds.Width;
            }

            rest = rest[length..].TrimStart();
        }

        return false;
    }

    // How much of the text the next line takes: whole words, or the letters that fit of a word longer than a line.
    private static int Break(BitmapFont font, ReadOnlySpan<char> text, float width)
    {
        if (Width(font, text) <= width)
        {
            return text.Length;
        }

        int fits = 1;
        while (fits < text.Length && Width(font, text[..(fits + 1)]) <= width)
        {
            fits++;
        }

        int space = text[..Math.Min(fits + 1, text.Length)].LastIndexOf(' ');
        return space > 0 ? space : fits;
    }

    private static float Width(BitmapFont font, ReadOnlySpan<char> text) =>
        font.MeasureString(text, TextLayoutOptions.Default, UiMetrics.CaptionScale).Width;
}
