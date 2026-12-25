// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Settings;

/// <summary>What an option row holds: its name on the left and, at the right end, a check box or the value.</summary>
internal static class SettingsOptionRow
{
    private const float Pad = UiMetrics.CardInset;

    /// <summary>Draws the plate of a setting's row and, for a yes or no, its check box.</summary>
    public static void DrawSkin(in SettingsSkinPass pass, RectangleF rect, SettingRow row)
    {
        bool hover = pass.Mouse is { } point && rect.Contains(point);
        UiRow.Draw(pass.SpriteBatch, pass.Skin, in rect, hover);
        if (row.Kind == SettingRowKind.Switch)
        {
            DrawSwitch(pass.SpriteBatch, pass.Skin, in rect, row.IsOn, hover);
        }
    }

    /// <summary>Draws the check box of a yes or no option in a skin pass.</summary>
    public static void DrawSwitch(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF row, bool on, bool hover)
    {
        RectangleF end = new(row.Right - Pad - UiCheckBox.BoxSide, row.Y, UiCheckBox.BoxSide, row.Height);
        UiCheckBox.Draw(spriteBatch, skin, in end, on, hover);
    }

    /// <summary>Draws the name and the value in a text pass; a yes or no option has no value.</summary>
    public static void DrawText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        in RectangleF row,
        string label,
        ReadOnlySpan<char> value,
        ColorRgba outline,
        bool locked = false,
        float lift = 0f)
    {
        float y = MathF.Round(row.Y + ((row.Height - (font.LineHeight * UiMetrics.BodyScale)) * 0.5f) - lift);
        float right = row.Right - Pad;
        float labelRight = right - UiCheckBox.BoxSide - UiMetrics.Space2;
        if (!value.IsEmpty)
        {
            Span<char> scratch = stackalloc char[128];
            ReadOnlySpan<char> shown = NineSliceUiSkin.TruncateToWidth(font, value, row.Width * 0.5f, scratch, out TextMeasureOutcome measure, UiMetrics.BodyScale);
            float x = MathF.Round(right - measure.Width);
            spriteBatch.DrawOutlinedString(font, shown, new Vector2(x, y), locked ? UiPalette.TextMuted : UiPalette.TextWarm, outline, 1, UiMetrics.BodyScale);
            labelRight = x - UiMetrics.Space2;
        }

        NineSliceUiSkin.DrawTruncatedOutlinedString(
            spriteBatch,
            font,
            label,
            new Vector2(row.X + Pad, y),
            MathF.Max(0f, labelRight - row.X - Pad),
            locked ? UiPalette.TextMuted : UiPalette.TextPrimary,
            outline,
            UiMetrics.BodyScale);
    }
}
