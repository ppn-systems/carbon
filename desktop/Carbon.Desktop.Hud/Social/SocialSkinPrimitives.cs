// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Social;

/// <summary>
/// Night-glass parts (docs/art/hud-ui.md) shared by the Social modal tabs (ADR-066): buttons with a selection bar, list
/// rows and bounded text.
/// </summary>
internal static class SocialSkinPrimitives
{
    private const float SelectedBarHeight = 3f;
    private const float HintInset = 8f;

    /// <summary>Draws a button; a <paramref name="selected"/> tab, filter or sort chip gets the ember bar under it.</summary>
    public static void DrawButton(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        in RectangleF bounds,
        UiButtonKind kind,
        UiButtonState state,
        bool selected = false)
    {
        if (state != UiButtonState.Disabled)
        {
            skin.ControlSink?.Add(bounds);
        }

        UiButton.Draw(spriteBatch, skin, in bounds, kind, state);
        if (selected)
        {
            skin.DrawFill(spriteBatch, new RectangleF(bounds.X, bounds.Bottom - SelectedBarHeight, bounds.Width, SelectedBarHeight), UiPalette.Ember);
        }
    }

    public static void DrawRowSlot(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF bounds, bool hovered, bool selected)
    {
        skin.ControlSink?.Add(bounds);
        UiSurface.DrawSlot(spriteBatch, skin, in bounds, empty: false, hover: hovered, accent: selected ? UiPalette.Ember : default);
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

    /// <summary>Draws a sentence wrapped inside <paramref name="bounds"/> and centred, so a long one is never cut.</summary>
    public static void DrawHint(SpriteBatch spriteBatch, BitmapFont font, string text, in RectangleF bounds, ColorRgba color, float scale = 1f)
    {
        TextLayoutOptions wrap = new(bounds.Width - (HintInset * 2f), wordWrap: true);
        TextMeasureOutcome size = font.MeasureString(text.AsSpan(), wrap, scale);
        Vector2 at = new(
            MathF.Floor(bounds.X + ((bounds.Width - size.Width) * 0.5f)),
            MathF.Floor(bounds.Y + ((bounds.Height - size.Height) * 0.5f)));
        spriteBatch.DrawOutlinedString(font, text.AsSpan(), at, in wrap, color, UiPalette.TextOutline, 1, scale);
    }

    /// <summary>
    /// Draws one line of a row, cut at <paramref name="maxWidth"/>; a cut line is offered as the tooltip of
    /// <paramref name="row"/>.
    /// </summary>
    public static void DrawRowText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        string text,
        Vector2 position,
        float maxWidth,
        ColorRgba color,
        SocialPointer pointer,
        in RectangleF row,
        float scale = 1f)
    {
        NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, text.AsSpan(), position, maxWidth, color, UiPalette.TextOutline, scale);
        pointer.OfferCutText(text, font.MeasureString(text.AsSpan(), TextLayoutOptions.Default, scale).Width, maxWidth, in row);
    }

    /// <summary>The party invite button of a detail card: the full width, above the whisper button.</summary>
    public static RectangleF PartyButtonRect(in RectangleF detailCard, in RectangleF whisperRect, float scale)
    {
        float pad = MathF.Round(12f * scale);
        float height = MathF.Round(26f * scale);
        return new RectangleF(detailCard.X + pad, whisperRect.Y - MathF.Round(6f * scale) - height, detailCard.Width - (pad * 2f), height);
    }
}
