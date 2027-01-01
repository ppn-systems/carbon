// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Windowing.Configuration;

namespace Carbon.Graphics.Windowing.Window;

/// <summary>The decisions behind a display mode that need no monitor and no windowing library.</summary>
public static class DisplayModeRules
{
    /// <summary>The narrowest windowed size that is remembered.</summary>
    public const int MinimumWindowWidth = 960;

    /// <summary>The lowest windowed size that is remembered.</summary>
    public const int MinimumWindowHeight = 540;

    /// <summary>Gets the mode the fullscreen shortcut goes to: out of any full mode, or back into the last one.</summary>
    public static WindowDisplayMode Toggle(WindowDisplayMode current, WindowDisplayMode lastFullMode) =>
        current == WindowDisplayMode.Windowed ? lastFullMode : WindowDisplayMode.Windowed;

    /// <summary>Gets the frame rate limit in frames per second, or 0 for none: the cap counts only with VSync off.</summary>
    public static double FrameRateLimit(bool vsync, int frameCap) => vsync ? 0.0 : Math.Max(0, frameCap);
}
