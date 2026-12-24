// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using Carbon.Desktop.Abstractions.Configuration.Ini;

namespace Carbon.Desktop.Abstractions.Configuration;

/// <summary>
/// The <c>[window]</c> section of <c>settings.ini</c>. It is apart from <see cref="UiSettings"/> because the window
/// changes on its own (F11), while several screens hold their own loaded settings: <see cref="UiSettings.Save"/> keeps
/// the section as it is on disk, and only <see cref="Save"/> writes it.
/// </summary>
/// <param name="Mode">The display mode: <c>windowed</c>, <c>borderless</c> or <c>fullscreen</c>.</param>
/// <param name="FullMode">The full mode the fullscreen shortcut enters from a window.</param>
/// <param name="Width">Windowed width in pixels.</param>
/// <param name="Height">Windowed height in pixels.</param>
/// <param name="VSync">Whether presentation waits for the monitor.</param>
/// <param name="FrameCap">One of <see cref="FrameCaps"/>; used only with VSync off.</param>
public sealed record WindowPreferences(
    string Mode = "windowed",
    string FullMode = "borderless",
    int Width = 1280,
    int Height = 720,
    bool VSync = true,
    int FrameCap = 0)
{
    private static readonly int[] s_frameCaps = [60, 120, 144, 0];

    /// <summary>Gets the frame caps a player can choose, in the order Settings cycles them; 0 is unlimited.</summary>
    public static ReadOnlySpan<int> FrameCaps => s_frameCaps;

    /// <summary>Gets the cap after <paramref name="current"/>.</summary>
    public static int NextFrameCap(int current) => s_frameCaps[(Array.IndexOf(s_frameCaps, current) + 1) % s_frameCaps.Length];

    /// <summary>Loads the section of <paramref name="filePath"/> (or the default <c>settings.ini</c>); defaults where it says nothing usable.</summary>
    public static WindowPreferences LoadOrDefault(string? filePath = null) => UiSettingsStore.LoadWindow(filePath);

    /// <summary>Writes the section to <paramref name="filePath"/> (or the default <c>settings.ini</c>), keeping the other sections.</summary>
    public void Save(string? filePath = null) => UiSettingsStore.SaveWindow(this, filePath);

    internal static WindowPreferences Read(IniDocument document)
    {
        WindowPreferences result = new();
        foreach (IniEntry entry in document.InSection("window"))
        {
            string value = entry.Value.Trim();
            result = entry.Key switch
            {
                "mode" when value is "windowed" or "borderless" or "fullscreen" => result with { Mode = value },
                "full_mode" when value is "borderless" or "fullscreen" => result with { FullMode = value },
                "size" when TryParseSize(value, out int width, out int height) => result with { Width = width, Height = height },
                "vsync" when bool.TryParse(value, out bool vsync) => result with { VSync = vsync },
                "frame_cap" when int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int cap)
                    && Array.IndexOf(s_frameCaps, cap) >= 0 => result with { FrameCap = cap },
                _ => result,
            };
        }

        return result;
    }

    internal IEnumerable<string> ToIniLines() =>
    [
        "[window]",
        $"mode = {this.Mode}",
        $"full_mode = {this.FullMode}",
        "size = " + this.Width.ToString(CultureInfo.InvariantCulture) + "x" + this.Height.ToString(CultureInfo.InvariantCulture),
        $"vsync = {(this.VSync ? "true" : "false")}",
        $"frame_cap = {this.FrameCap.ToString(CultureInfo.InvariantCulture)}",
    ];

    private static bool TryParseSize(string value, out int width, out int height)
    {
        width = 0;
        height = 0;
        string[] parts = value.Split('x', StringSplitOptions.TrimEntries);
        return parts.Length == 2
            && int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out width)
            && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out height);
    }
}
