// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Hud.Tooltips;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Codex;

/// <summary>
/// A label that wraps once before it is cut, and the tooltip that holds the full text of a cut one
/// (docs/art/hud-ui.md). Draws from spans, so an unchanged label allocates nothing.
/// </summary>
internal static class TwoLineText
{
    /// <summary>Draws <paramref name="text"/> in <paramref name="box"/> on one or two lines.</summary>
    /// <returns><see langword="true"/> when part of the text was cut.</returns>
    public static bool Draw(SpriteBatch spriteBatch, BitmapFont font, string text, in RectangleF box, ColorRgba color, bool centered = false, float scale = UiMetrics.CaptionScale)
    {
        ReadOnlySpan<char> all = text;
        float line = MathF.Floor(box.Height * 0.5f);
        if (Width(font, all, scale) <= box.Width)
        {
            Line(spriteBatch, font, all, new RectangleF(box.X, box.Y, box.Width, centered ? box.Height : line), color, centered, scale);
            return false;
        }

        int split = all.LastIndexOf(' ');
        while (split > 0 && Width(font, all[..split], scale) > box.Width)
        {
            split = all[..split].LastIndexOf(' ');
        }

        if (split <= 0)
        {
            Line(spriteBatch, font, all, new RectangleF(box.X, box.Y, box.Width, line), color, centered, scale);
            return true;
        }

        ReadOnlySpan<char> rest = all[(split + 1)..];
        Line(spriteBatch, font, all[..split], new RectangleF(box.X, box.Y, box.Width, line), color, centered, scale);
        Line(spriteBatch, font, rest, new RectangleF(box.X, box.Y + line, box.Width, line), color, centered, scale);
        return Width(font, rest, scale) > box.Width;
    }

    /// <summary>Draws <paramref name="text"/> in a tooltip beside <paramref name="anchor"/>; call it last in the text pass.</summary>
    public static void DrawTip(SpriteBatch spriteBatch, NineSliceUiSkin skin, BitmapFont font, string text, in RectangleF anchor, int viewportWidth, int viewportHeight)
    {
        TextMeasureOutcome size = font.MeasureString(text, TextLayoutOptions.Default, UiMetrics.BodyScale);
        RectangleF box = TooltipPlacement.Place(
            new Vector2(MathF.Ceiling(size.Width) + 16f, MathF.Ceiling(size.Height) + 10f), in anchor, default, viewportWidth, viewportHeight);
        skin.DrawFill(spriteBatch, in box, UiPalette.GlassWindow);
        skin.DrawOutline(spriteBatch, in box, UiPalette.Hairline);
        spriteBatch.DrawOutlinedString(font, text, new Vector2(box.X + 8f, box.Y + 5f), UiPalette.TextPrimary, UiPalette.TextOutline, 1, UiMetrics.BodyScale);
    }

    private static float Width(BitmapFont font, ReadOnlySpan<char> text, float scale) =>
        font.MeasureString(text, TextLayoutOptions.Default, scale).Width;

    private static void Line(SpriteBatch spriteBatch, BitmapFont font, ReadOnlySpan<char> text, in RectangleF box, ColorRgba color, bool centered, float scale)
    {
        if (centered)
        {
            NineSliceUiSkin.DrawCenteredTruncatedText(spriteBatch, font, text, in box, box.Width, color, UiPalette.TextOutline, scale);
        }
        else
        {
            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, text, new Vector2(box.X, box.Y), box.Width, color, UiPalette.TextOutline, scale);
        }
    }
}
