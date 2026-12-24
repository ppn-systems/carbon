// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Common;

/// <summary>Writes a stack's size in the bottom-right corner of its slot.</summary>
internal static class StackCountLabel
{
    /// <summary>Draws <paramref name="count"/> in <paramref name="slot"/>; nothing when the slot holds none.</summary>
    internal static void Draw(SpriteBatch spriteBatch, BitmapFont font, int count, RectangleF slot, ColorRgba outline)
    {
        if (count <= 0)
        {
            return;
        }

        Span<char> buf = stackalloc char[16];
        if (!count.TryFormat(buf, out int len, provider: CultureInfo.InvariantCulture))
        {
            return;
        }

        ReadOnlySpan<char> text = buf[..len];
        TextMeasureOutcome size = font.MeasureString(text, TextLayoutOptions.Default, UiMetrics.BodyScale);
        spriteBatch.DrawOutlinedString(font, text, new Vector2(slot.Right - size.Width - 3f, slot.Bottom - size.Height - 1f), UiPalette.TextPrimary, outline, 1, UiMetrics.BodyScale);
    }
}
