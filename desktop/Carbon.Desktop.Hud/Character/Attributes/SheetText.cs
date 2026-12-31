// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Character.Attributes;

/// <summary>A line of the sheet's text: outlined, on whole units and cut to its width.</summary>
internal static class SheetText
{
    public static void Draw(SpriteBatch spriteBatch, BitmapFont font, string text, float x, float y, float width, ColorRgba color, float scale = UiMetrics.BodyScale) =>
        UiText.DrawTruncatedOutlinedString(spriteBatch, font, text, new Vector2(MathF.Round(x), MathF.Round(y)), width, color, UiPalette.TextOutline, scale);

    /// <summary>Draws <paramref name="text"/> so that it ends at <paramref name="right"/>; returns where it starts.</summary>
    public static float DrawRight(SpriteBatch spriteBatch, BitmapFont font, string text, float right, float y, ColorRgba color, float scale = UiMetrics.BodyScale)
    {
        float width = font.MeasureString(text, scale: scale).Width;
        float left = MathF.Floor(right - width);
        Draw(spriteBatch, font, text, left, y, width + 1f, color, scale);
        return left;
    }
}
