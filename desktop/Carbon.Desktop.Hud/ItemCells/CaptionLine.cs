// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.ItemCells;

/// <summary>The first line of a card: what the card holds on the left, how much of it on the right, both muted.</summary>
internal static class CaptionLine
{
    public const float Height = BagGrid.CaptionHeight;

    public static void Draw(SpriteBatch spriteBatch, BitmapFont font, in RectangleF line, string label, ReadOnlySpan<char> right = default)
    {
        ArgumentNullException.ThrowIfNull(font);
        float y = MathF.Floor(line.Y + ((line.Height - (font.LineHeight * UiMetrics.CaptionScale)) * 0.5f));
        spriteBatch.DrawOutlinedString(font, label, new Vector2(line.X, y), UiPalette.TextMuted, UiPalette.TextOutline, UiMetrics.CaptionScale);
        if (!right.IsEmpty)
        {
            float width = font.MeasureString(right, TextLayoutOptions.Default, UiMetrics.CaptionScale).Width;
            spriteBatch.DrawOutlinedString(
                font, right, new Vector2(MathF.Floor(line.Right - width), y), UiPalette.TextMuted, UiPalette.TextOutline, UiMetrics.CaptionScale);
        }
    }

    /// <summary>Writes "<paramref name="used"/>/<paramref name="total"/>" into <paramref name="destination"/> without allocating.</summary>
    public static ReadOnlySpan<char> Fill(Span<char> destination, int used, int total)
    {
        // Not an interpolated TryWrite: its holes box the numbers until the method is optimised.
        NumberText numbers = GameText.Numbers;
        int length = numbers.Quantity(used, destination);
        destination[length++] = '/';
        int digits = numbers.Quantity(total, destination[length..]);
        return destination[..(length + digits)];
    }
}
