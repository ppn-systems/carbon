// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Menu;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Settings.Diagnostics;

/// <summary>
/// The quiet plate of the debug facts, at the left foot of the space it is given. With little room it shows fewer lines of
/// the log. It takes no clicks.
/// </summary>
internal static class DebugPanelWidget
{
    /// <summary>The width of the plate.</summary>
    public const float Width = 320f;

    private const float Pad = 8f;
    private const float Rule = 9f;
    private const float Margin = 16f;

    /// <summary>Gets the plate for the lines of <paramref name="text"/> inside the space, and how many lines of the log fit.</summary>
    public static (RectangleF Plate, int LogLines) Place(float lineHeight, float top, float bottom, DebugPanelText text)
    {
        ArgumentNullException.ThrowIfNull(text);
        float facts = (Pad * 2f) + (text.Facts.Length * lineHeight);
        int room = Math.Max(0, (int)MathF.Floor((bottom - top - facts - Rule) / lineHeight));
        int lines = Math.Min(text.Log.Length, room);
        float height = facts + (lines > 0 ? Rule + (lines * lineHeight) : 0f);
        return (new RectangleF(Margin, MathF.Floor(bottom - height), Width, height), lines);
    }

    /// <summary>Draws the panel between <paramref name="top"/> and <paramref name="bottom"/> of the canvas.</summary>
    public static void Draw(SpriteBatch spriteBatch, NineSliceUiSkin skin, BitmapFont font, float top, float bottom, DebugPanelText text)
    {
        ArgumentNullException.ThrowIfNull(skin);
        ArgumentNullException.ThrowIfNull(font);
        ArgumentNullException.ThrowIfNull(text);
        float lineHeight = MathF.Ceiling(font.LineHeight);
        (RectangleF plate, int lines) = Place(lineHeight, top, bottom, text);
        HudPlate.Draw(spriteBatch, skin, in plate);

        Span<char> scratch = stackalloc char[256];
        float y = plate.Y + Pad;
        ReadOnlySpan<string> facts = text.Facts;
        for (int i = 0; i < facts.Length; i++)
        {
            Line(spriteBatch, font, facts[i], plate.X + Pad, y, UiPalette.TextPrimary, scratch);
            y += lineHeight;
        }

        if (lines == 0)
        {
            return;
        }

        skin.DrawFill(spriteBatch, new RectangleF(plate.X + Pad, y + 4f, plate.Width - (Pad * 2f), 1f), UiPalette.Hairline);
        y += Rule;
        ReadOnlySpan<(string Text, bool IsError)> log = text.Log[^lines..];
        for (int i = 0; i < log.Length; i++)
        {
            Line(spriteBatch, font, log[i].Text, plate.X + Pad, y, log[i].IsError ? MenuPalette.WarningText : UiPalette.TextMuted, scratch);
            y += lineHeight;
        }
    }

    private static void Line(SpriteBatch spriteBatch, BitmapFont font, ReadOnlySpan<char> text, float x, float y, ColorRgba color, Span<char> scratch)
    {
        ReadOnlySpan<char> fitted = UiText.TruncateToWidth(font, text[..Math.Min(text.Length, scratch.Length - 2)], Width - (Pad * 2f), scratch, out TextMeasureOutcome _);
        spriteBatch.DrawOutlinedString(font, fitted, new Vector2(x, MathF.Floor(y)), color, UiPalette.TextOutline, 1f);
    }
}
