// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Trade;

/// <summary>The small outlined lines of the trader window, each cut at the width it has.</summary>
internal static class TradeText
{
    public static void Draw(
        SpriteBatch spriteBatch, BitmapFont font, ReadOnlySpan<char> text, float x, float y, float width, ColorRgba color, float scale = UiMetrics.CaptionScale) =>
        NineSliceUiSkin.DrawTruncatedOutlinedString(
            spriteBatch, font, text, new Vector2(MathF.Floor(x), MathF.Floor(y)), width, color, UiPalette.TextOutline, scale);

    /// <summary>Gets where a line starts so that it is centred on <paramref name="middle"/>.</summary>
    public static float Top(BitmapFont font, float middle, float scale = UiMetrics.CaptionScale) => middle - (font.LineHeight * scale * 0.5f);
}
