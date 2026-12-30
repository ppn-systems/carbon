// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Abstractions.Configuration.Settings;

/// <summary>
/// What the window is like. It is apart from <see cref="UiSettings"/> because the window changes on its own (F11):
/// <see cref="WindowPreferenceFile"/> alone writes it.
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
}
