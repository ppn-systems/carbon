// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Graphics.Windowing.Configuration;
using Carbon.Graphics.Windowing.Window;

namespace Carbon.Desktop;

/// <summary>
/// Joins the window to the <c>window.</c> lines of <c>settings.ini</c>: the saved choices shape the window at start, and it saves
/// each change. A forced size (<c>CARBON_WINDOW_SIZE</c>) replaces mode and size, and then nothing is written.
/// </summary>
internal sealed class WindowPreferenceBinding
{
    private readonly (int Width, int Height)? _forcedSize;
    private readonly string? _filePath;

    private WindowPreferenceFile File => new(_filePath ?? UiSettingsStore.PlayerPath);

    public WindowPreferenceBinding((int Width, int Height)? forcedSize, string? filePath = null)
    {
        _forcedSize = forcedSize;
        _filePath = filePath;
    }

    /// <summary>Sets mode, size, VSync and frame cap of a window about to be created.</summary>
    public void Configure(WindowSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        WindowPreferences saved = this.File.Load();
        settings.DisplayMode = _forcedSize is null ? ToMode(saved.Mode) : WindowDisplayMode.Windowed;
        settings.LastFullMode = ToMode(saved.FullMode);
        (settings.Width, settings.Height) = _forcedSize ?? AtLeastMinimum(saved.Width, saved.Height);
        settings.ClampSizeToMonitor = _forcedSize is null;
        settings.IsVSyncEnabled = saved.VSync;
        settings.FrameCap = saved.FrameCap;
    }

    /// <summary>Writes what <paramref name="window"/> has now; called on each change and when it closes.</summary>
    public void Save(IGameWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);
        if (_forcedSize is not null)
        {
            return;
        }

        (int width, int height) = AtLeastMinimum(window.WindowedSize.Width, window.WindowedSize.Height);
        this.File.Save(
            new WindowPreferences(ToValue(window.DisplayMode), ToValue(window.LastFullMode), width, height, window.IsVSyncEnabled, window.FrameCap));
    }

    private static (int Width, int Height) AtLeastMinimum(int width, int height) =>
        (Math.Max(width, DisplayModeRules.MinimumWindowWidth), Math.Max(height, DisplayModeRules.MinimumWindowHeight));

    private static WindowDisplayMode ToMode(string value) => value switch
    {
        "borderless" => WindowDisplayMode.Borderless,
        "fullscreen" => WindowDisplayMode.Fullscreen,
        _ => WindowDisplayMode.Windowed,
    };

    private static string ToValue(WindowDisplayMode mode) => mode switch
    {
        WindowDisplayMode.Borderless => "borderless",
        WindowDisplayMode.Fullscreen => "fullscreen",
        WindowDisplayMode.Windowed or _ => "windowed",
    };
}
