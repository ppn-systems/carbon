// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Windowing.Configuration;

namespace Carbon.Desktop.Hud.Settings;

/// <summary>
/// Shared localization label resolvers, tile drawing primitives, and prebuilt numeric labels for settings pages
/// and menu screens (SRP / zero-allocation rendering).
/// </summary>
internal static class SettingsOptionLabels
{
    internal static readonly ColorRgba ToggleOnFill = new(26, 62, 48, 236);
    internal static readonly ColorRgba ToggleOnHoverFill = new(38, 92, 68, 240);
    internal static readonly ColorRgba ToggleOnValueText = new(120, 226, 150, 255);
    internal static readonly string[] PercentText = BuildPercentText();

    private static readonly string[] s_zoomLabels = ["settings.zoom.wide", "settings.zoom.standard", "settings.zoom.close"];
    private static readonly string[] s_qualityLabels = ["settings.quality.low", "settings.quality.medium", "settings.quality.high"];

    /// <summary>Gets the localization key for camera zoom <paramref name="preset"/>.</summary>
    internal static string ZoomLabelKey(int preset) =>
        s_zoomLabels[Math.Clamp(preset, 0, s_zoomLabels.Length - 1)];

    /// <summary>Gets the localization key for graphics quality <paramref name="quality"/>.</summary>
    internal static string GraphicsQualityLabelKey(GraphicsQuality quality) =>
        s_qualityLabels[Math.Clamp((int)quality, 0, s_qualityLabels.Length - 1)];

    /// <summary>Gets the localization key for UI scale <paramref name="choice"/>.</summary>
    internal static string UiScaleLabelKey(float? choice) => choice switch
    {
        null => "settings.ui_scale.auto",
        <= 1.05f => "settings.ui_scale.x1",
        <= 1.3f => "settings.ui_scale.x1_25",
        <= 1.6f => "settings.ui_scale.x1_5",
        _ => "settings.ui_scale.x2",
    };

    /// <summary>Gets the localization key for display mode <paramref name="mode"/>.</summary>
    internal static string WindowModeLabelKey(WindowDisplayMode mode) => mode switch
    {
        WindowDisplayMode.Borderless => "settings.window_mode.borderless",
        WindowDisplayMode.Fullscreen => "settings.window_mode.fullscreen",
        WindowDisplayMode.Windowed or _ => "settings.window_mode.windowed",
    };

    /// <summary>Formats a frame cap; 0 is unlimited.</summary>
    internal static string FrameCapText(int frameCap) => frameCap switch
    {
        60 => "60",
        120 => "120",
        144 => "144",
        _ => GameText.Get("settings.frame_cap.unlimited"),
    };

    /// <summary>Gets localized On/Off text for a boolean toggle.</summary>
    internal static string ToggleOnOffText(bool enabled) =>
        GameText.Get(enabled ? "settings.on" : "settings.off");

    /// <summary>Formats a pre-allocated <c>0..100</c> percentage/scale label or <c>auto</c>.</summary>
    internal static string PixelScaleText(int? pixelScaleChoice) =>
        pixelScaleChoice is { } pixelScale
            ? PercentText[Math.Clamp(pixelScale, 0, 100)]
            : GameText.Get("settings.ui_scale.auto");

    internal static void DrawToggleButton(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF rect, bool on, bool hover)
    {
        ColorRgba fill = on
            ? (hover ? ToggleOnHoverFill : ToggleOnFill)
            : (hover ? UiPalette.SlotHoverFill : UiPalette.SlotFill);
        ColorRgba border = hover
            ? UiPalette.BorderActive
            : (on ? UiPalette.ConfirmBorder : UiPalette.BorderSubtle);
        skin.DrawButton(spriteBatch, in rect, fill, border);
    }

    internal static void DrawOptionTileText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        in RectangleF rect,
        string labelText,
        string valueText,
        bool isToggle,
        bool toggleOn,
        ColorRgba outline)
    {
        const float padX = 14f;
        ColorRgba labelColor = isToggle && !toggleOn ? UiPalette.TextMuted : UiPalette.TextPrimary;
        ColorRgba valueColor = isToggle
            ? (toggleOn ? ToggleOnValueText : UiPalette.TextMuted)
            : UiPalette.TextWarm;

        TextMeasureOutcome valMeasure = font.MeasureString(valueText, TextLayoutOptions.Default, 1f);
        TextMeasureOutcome lblMeasure = font.MeasureString(labelText, TextLayoutOptions.Default, 1f);
        float textY = rect.Y + MathF.Floor((rect.Height - MathF.Max(lblMeasure.Height, valMeasure.Height)) * 0.5f);
        float valueX = rect.Right - padX - valMeasure.Width;
        float maxLabelW = MathF.Max(0f, valueX - (rect.X + padX) - 10f);

        NineSliceUiSkin.DrawTruncatedOutlinedString(
            spriteBatch,
            font,
            labelText,
            new Vector2(rect.X + padX, textY),
            maxLabelW,
            labelColor,
            outline,
            1f);
        spriteBatch.DrawOutlinedString(
            font,
            valueText,
            new Vector2(valueX, textY),
            valueColor,
            outline,
            1,
            1f);
    }

    private static string[] BuildPercentText()
    {
        string[] text = new string[101];
        for (int i = 0; i <= 100; i++)
        {
            text[i] = i.ToString(CultureInfo.InvariantCulture);
        }

        return text;
    }
}
