// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Social;

/// <summary>
/// Shared nine-slice button/row fills and bounded centered text helpers for all Social modal tabs (ADR-066).
/// </summary>
internal static class SocialSkinPrimitives
{
    public static void DrawButton(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        in RectangleF bounds,
        bool enabled,
        bool hovered,
        bool selected = false)
    {
        ColorRgba fill = !enabled
            ? UiPalette.SlotFill
            : selected
                ? UiPalette.SlotSelectedFill
                : hovered ? UiPalette.SlotHoverFill : UiPalette.CardFill;
        ColorRgba border = !enabled
            ? UiPalette.BorderSubtle
            : selected || hovered ? UiPalette.BorderActive : UiPalette.BorderOuter;
        if (enabled)
        {
            skin.ControlSink?.Add(bounds);
        }

        skin.DrawButton(spriteBatch, in bounds, fill, border);
    }

    public static void DrawRowSlot(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        in RectangleF bounds,
        bool hovered,
        bool selected)
    {
        ColorRgba fill = selected
            ? UiPalette.SlotSelectedFill
            : hovered ? UiPalette.SlotHoverFill : UiPalette.SlotFill;
        ColorRgba border = selected
            ? UiPalette.BorderActive
            : hovered ? UiPalette.BorderOuter : UiPalette.BorderSubtle;
        skin.ControlSink?.Add(bounds);
        skin.DrawSlot(spriteBatch, in bounds, fill, border);
    }

    public static void DrawCenteredText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        string text,
        in RectangleF bounds,
        ColorRgba color,
        float scale = 1f) =>
        NineSliceUiSkin.DrawCenteredTruncatedText(
            spriteBatch,
            font,
            text.AsSpan(),
            in bounds,
            MathF.Max(12f, bounds.Width - 10f),
            color,
            UiPalette.TextOutline,
            scale);
}
