// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Economy.LuckyWheel;

/// <summary>A word of the Lucky Wheel window: from a point, or centred on a line.</summary>
internal static class LuckyWheelWords
{
    public static void At(in HudWindowFrame f, ReadOnlySpan<char> text, float x, float y, ColorRgba color, float scale = UiMetrics.BodyScale) =>
        f.SpriteBatch.DrawOutlinedString(
            f.Font, text, new Vector2(MathF.Floor(x), MathF.Floor(y)), color, UiPalette.TextOutline, scale);

    public static void Center(
        in HudWindowFrame f, ReadOnlySpan<char> text, in RectangleF line, float y, ColorRgba color, float scale = UiMetrics.BodyScale)
    {
        float width = f.Font.MeasureString(text, TextLayoutOptions.Default, scale).Width;
        At(in f, text, line.X + ((line.Width - width) * 0.5f), y, color, scale);
    }
}
