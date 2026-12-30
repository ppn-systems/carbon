// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Graphics.Windowing.Configuration;

namespace Carbon.Desktop.Hud.Settings;

/// <summary>
/// Shared localization label resolvers and prebuilt numeric labels for settings pages and menu screens
/// (zero-allocation rendering).
/// </summary>
internal static class SettingsOptionLabels
{
    internal static readonly string[] PercentText = BuildPercentText();

    private static readonly string[] s_zoomLabels = ["settings.zoom.wide", "settings.zoom.standard", "settings.zoom.close"];
    private static readonly string[] s_qualityLabels = ["settings.quality.low", "settings.quality.medium", "settings.quality.high"];

    /// <summary>Gets the localization key for camera zoom <paramref name="preset"/>.</summary>
    internal static string ZoomLabelKey(int preset) =>
        s_zoomLabels[Math.Clamp(preset, 0, s_zoomLabels.Length - 1)];

    /// <summary>Gets the localization key for graphics quality <paramref name="choice"/>.</summary>
    internal static string GraphicsQualityLabelKey(GraphicsQuality? choice) => choice is { } quality
        ? s_qualityLabels[Math.Clamp((int)quality, 0, s_qualityLabels.Length - 1)]
        : "settings.quality.auto";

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

    private static string[] BuildPercentText()
    {
        string[] text = new string[101];
        for (int i = 0; i <= 100; i++)
        {
            text[i] = NumberText.Ungrouped(i);
        }

        return text;
    }
}
