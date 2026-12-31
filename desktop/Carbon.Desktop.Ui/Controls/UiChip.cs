// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Ui.Controls;

/// <summary>A filter or a mode that is on or off.</summary>
internal static class UiChip
{
    public const float Height = 24f;

    private const float FootHeight = 2f;

    private static readonly ColorRgba s_off = new(255, 255, 255, 12);
    private static readonly ColorRgba s_hover = new(255, 255, 255, 22);
    private static readonly ColorRgba s_on = new(255, 255, 255, 32);

    /// <summary>Draws the chip in a skin pass.</summary>
    public static void Draw(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF bounds, bool on, bool hover)
    {
        ArgumentNullException.ThrowIfNull(skin);
        skin.DrawFill(spriteBatch, in bounds, on ? s_on : hover ? s_hover : s_off);
        if (on)
        {
            skin.DrawEdge(spriteBatch, in bounds, UiSide.Bottom, FootHeight, UiPalette.Ember);
        }
    }

    /// <summary>Draws the label in a text pass.</summary>
    public static void DrawText(SpriteBatch spriteBatch, BitmapFont font, ReadOnlySpan<char> label, in RectangleF bounds, bool on) =>
        UiText.DrawCenteredTruncatedText(
            spriteBatch, font, label, in bounds, bounds.Width - UiMetrics.Space2, on ? UiPalette.TextPrimary : UiPalette.TextMuted, UiPalette.TextOutline, UiMetrics.BodyScale);
}
