// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Ui.Controls;

/// <summary>Yes or no: a box with a pixel tick; the whole row takes the click.</summary>
internal static class UiCheckBox
{
    public const float BoxSide = 14f;

    private static readonly ColorRgba s_box = new(6, 8, 12, 200);

    /// <summary>Gets the box at the left of <paramref name="row"/>.</summary>
    public static RectangleF BoxRect(in RectangleF row) => new(row.X, MathF.Round(row.Y + ((row.Height - BoxSide) * 0.5f)), BoxSide, BoxSide);

    /// <summary>Draws the box in a skin pass.</summary>
    public static void Draw(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF row, bool on, bool hover)
    {
        ArgumentNullException.ThrowIfNull(skin);
        RectangleF box = BoxRect(in row);
        skin.DrawFill(spriteBatch, in box, s_box);
        skin.DrawRing(spriteBatch, in box, 1f, hover ? UiPalette.TextMuted : UiPalette.SlotOutline);
        if (on)
        {
            UiPixelGlyphs.Draw(spriteBatch, skin, UiPixelGlyph.Tick, new Vector2(box.X + (box.Width * 0.5f), box.Y + (box.Height * 0.5f)), UiPalette.Ember);
        }
    }

    /// <summary>Draws the label right of the box in a text pass.</summary>
    public static void DrawText(SpriteBatch spriteBatch, BitmapFont font, ReadOnlySpan<char> label, in RectangleF row, bool on) =>
        UiText.DrawTruncatedOutlinedString(
            spriteBatch,
            font,
            label,
            new Vector2(row.X + BoxSide + UiMetrics.Space2, MathF.Round(row.Y + ((row.Height - (font.LineHeight * UiMetrics.BodyScale)) * 0.5f))),
            row.Width - BoxSide - UiMetrics.Space2,
            on ? UiPalette.TextPrimary : UiPalette.TextMuted,
            UiPalette.TextOutline,
            UiMetrics.BodyScale);
}
