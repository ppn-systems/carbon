// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Fonts.Layout;

namespace Carbon.Desktop.Hud.Auction;

/// <summary>A word on a line of the auction window: at its left, ending at a column, or centred; middle of the line.</summary>
internal static class AuctionWords
{
    public static void Left(in HudWindowFrame f, string text, float x, in RectangleF line, ColorRgba color, float scale = UiMetrics.BodyScale)
    {
        if (text.Length > 0)
        {
            float y = MathF.Floor(line.Y + ((line.Height - (f.Font.LineHeight * scale)) * 0.5f));
            f.SpriteBatch.DrawOutlinedString(f.Font, text, new Vector2(MathF.Floor(x), y), color, UiPalette.TextOutline, 1, scale);
        }
    }

    public static void Right(in HudWindowFrame f, string text, float right, in RectangleF line, ColorRgba color) =>
        Left(in f, text, right - f.Font.MeasureString(text, TextLayoutOptions.Default, UiMetrics.BodyScale).Width, in line, color);

    public static void Center(in HudWindowFrame f, string text, in RectangleF line, ColorRgba color) =>
        Left(in f, text, line.X + ((line.Width - f.Font.MeasureString(text, TextLayoutOptions.Default, UiMetrics.BodyScale).Width) * 0.5f), in line, color);
}
