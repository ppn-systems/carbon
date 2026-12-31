// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Social.Mail;

/// <summary>A word of the mail window: from a point, or centred in a box.</summary>
internal static class MailWords
{
    public static void At(in HudWindowFrame f, string text, float x, float y, ColorRgba color, float scale = UiMetrics.BodyScale)
    {
        if (text.Length > 0)
        {
            f.SpriteBatch.DrawOutlinedString(
                f.Font, text, new Vector2(MathF.Floor(x), MathF.Floor(y)), color, UiPalette.TextOutline, scale);
        }
    }

    public static void Center(in HudWindowFrame f, string text, in RectangleF box, ColorRgba color)
    {
        TextMeasureOutcome size = f.Font.MeasureString(text, TextLayoutOptions.Default, UiMetrics.BodyScale);
        At(in f, text, box.X + ((box.Width - size.Width) * 0.5f), box.Y + ((box.Height - size.Height) * 0.5f), color);
    }
}
