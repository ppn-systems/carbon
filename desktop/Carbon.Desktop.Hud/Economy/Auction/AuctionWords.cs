// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Economy.Auction;

/// <summary>A word on a line of the auction window: at its left, ending at a column, or centred; middle of the line.</summary>
internal static class AuctionWords
{
    public static void Left(in HudWindowFrame f, string text, float x, in RectangleF line, ColorRgba color, float scale = UiMetrics.BodyScale)
    {
        if (text.Length > 0)
        {
            float y = MathF.Floor(line.Y + ((line.Height - (f.Font.LineHeight * scale)) * 0.5f));
            f.SpriteBatch.DrawOutlinedString(f.Font, text, new Vector2(MathF.Floor(x), y), color, UiPalette.TextOutline, scale);
        }
    }

    public static void Right(in HudWindowFrame f, string text, float right, in RectangleF line, ColorRgba color) =>
        Left(in f, text, right - f.Font.MeasureString(text, TextLayoutOptions.Default, UiMetrics.BodyScale).Width, in line, color);

    public static void Center(in HudWindowFrame f, string text, in RectangleF line, ColorRgba color) =>
        Left(in f, text, line.X + ((line.Width - f.Font.MeasureString(text, TextLayoutOptions.Default, UiMetrics.BodyScale).Width) * 0.5f), in line, color);

    /// <summary>Centres <paramref name="text"/> on the line, cut at its width.</summary>
    public static void Fitted(in HudWindowFrame f, string text, in RectangleF line, ColorRgba color)
    {
        float width = MathF.Min(line.Width, f.Font.MeasureString(text, TextLayoutOptions.Default, UiMetrics.BodyScale).Width);
        float y = MathF.Floor(line.Y + ((line.Height - (f.Font.LineHeight * UiMetrics.BodyScale)) * 0.5f));
        UiText.DrawTruncatedOutlinedString(
            f.SpriteBatch, f.Font, text, new Vector2(MathF.Floor(line.X + ((line.Width - width) * 0.5f)), y), line.Width, color,
            UiPalette.TextOutline, UiMetrics.BodyScale);
    }
}
