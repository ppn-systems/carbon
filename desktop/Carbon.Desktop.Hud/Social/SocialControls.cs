// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Social;

/// <summary>The faces of the window's buttons and chips, each one also a stop for the keyboard.</summary>
internal static class SocialControls
{
    private const float HintInset = 8f;

    public static void Button(
        SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF bounds, UiButtonKind kind, UiButtonState state)
    {
        ArgumentNullException.ThrowIfNull(skin);
        if (state != UiButtonState.Disabled)
        {
            skin.Requests.ControlSink?.Add(bounds);
        }

        UiButton.Draw(spriteBatch, skin, in bounds, kind, state);
    }

    public static void Chip(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF bounds, bool on, SocialPointer pointer)
    {
        ArgumentNullException.ThrowIfNull(skin);
        ArgumentNullException.ThrowIfNull(pointer);
        skin.Requests.ControlSink?.Add(bounds);
        UiChip.Draw(spriteBatch, skin, in bounds, on, pointer.Over(in bounds));
    }

    /// <summary>A line or a paragraph in the middle of an empty place.</summary>
    public static void Hint(SpriteBatch spriteBatch, BitmapFont font, string text, in RectangleF bounds)
    {
        ArgumentNullException.ThrowIfNull(font);
        TextLayoutOptions wrap = new(bounds.Width - (HintInset * 2f), wordWrap: true);
        float height = font.MeasureString(text, wrap, UiMetrics.BodyScale).Height;
        spriteBatch.DrawOutlinedString(
            font,
            text,
            new System.Numerics.Vector2(MathF.Floor(bounds.X + HintInset), MathF.Floor(bounds.Y + ((bounds.Height - height) * 0.5f))),
            in wrap,
            UiPalette.TextMuted,
            UiPalette.TextOutline,
            1,
            UiMetrics.BodyScale);
    }

    /// <summary>One cut line of text.</summary>
    public static void Line(
        SpriteBatch spriteBatch,
        BitmapFont font,
        ReadOnlySpan<char> text,
        float x,
        float y,
        float width,
        ColorRgba color,
        float scale = UiMetrics.BodyScale) =>
        NineSliceUiSkin.DrawTruncatedOutlinedString(
            spriteBatch, font, text, new System.Numerics.Vector2(MathF.Floor(x), MathF.Floor(y)), width, color, UiPalette.TextOutline, scale);

    /// <summary>Words wrapped from the top of <paramref name="bounds"/>.</summary>
    public static void Paragraph(SpriteBatch spriteBatch, BitmapFont font, string text, in RectangleF bounds, ColorRgba color)
    {
        TextLayoutOptions wrap = new(bounds.Width, wordWrap: true);
        spriteBatch.DrawOutlinedString(
            font,
            text,
            new System.Numerics.Vector2(MathF.Floor(bounds.X), MathF.Floor(bounds.Y)),
            in wrap,
            color,
            UiPalette.TextOutline,
            1,
            UiMetrics.CaptionScale);
    }
}
