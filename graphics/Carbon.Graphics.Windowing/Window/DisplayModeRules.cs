// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Windowing.Configuration;
using Silk.NET.Maths;
using Silk.NET.Windowing;

namespace Carbon.Graphics.Windowing.Window;

/// <summary>The decisions behind a display mode, apart from any native window.</summary>
public static class DisplayModeRules
{
    /// <summary>The narrowest windowed size that is remembered.</summary>
    public const int MinimumWindowWidth = 960;

    /// <summary>The lowest windowed size that is remembered.</summary>
    public const int MinimumWindowHeight = 540;

    /// <summary>
    /// Fits a windowed size to <paramref name="monitor"/> and keeps it at least
    /// <see cref="MinimumWindowWidth"/> × <see cref="MinimumWindowHeight"/>; the minimum wins on a smaller monitor.
    /// </summary>
    public static (int Width, int Height) ClampWindowSize(int width, int height, Vector2D<int> monitor) =>
        (Math.Max(MinimumWindowWidth, Math.Min(width, monitor.X)), Math.Max(MinimumWindowHeight, Math.Min(height, monitor.Y)));

    /// <summary>Gets the mode the fullscreen shortcut goes to: out of any full mode, or back into the last one.</summary>
    public static WindowDisplayMode Toggle(WindowDisplayMode current, WindowDisplayMode lastFullMode) =>
        current == WindowDisplayMode.Windowed ? lastFullMode : WindowDisplayMode.Windowed;

    /// <summary>Gets the frame rate limit in frames per second, or 0 for none: the cap counts only with VSync off.</summary>
    public static double FrameRateLimit(bool vsync, int frameCap) => vsync ? 0.0 : Math.Max(0, frameCap);

    /// <summary>Gets the centre position of a <paramref name="size"/> window on a monitor.</summary>
    public static Vector2D<int> Centre(Vector2D<int> monitorOrigin, Vector2D<int> monitorSize, Vector2D<int> size) =>
        new(monitorOrigin.X + Math.Max(0, (monitorSize.X - size.X) / 2), monitorOrigin.Y + Math.Max(0, (monitorSize.Y - size.Y) / 2));

    /// <summary>Plans <paramref name="mode"/> on a monitor.</summary>
    /// <param name="mode">The display mode.</param>
    /// <param name="monitorOrigin">Top-left corner of the monitor in screen coordinates.</param>
    /// <param name="monitorSize">Resolution of the monitor.</param>
    /// <param name="windowedSize">The size of the window when windowed.</param>
    /// <param name="resizable">Whether a windowed window can be resized.</param>
    public static DisplayModePlan Plan(
        WindowDisplayMode mode,
        Vector2D<int> monitorOrigin,
        Vector2D<int> monitorSize,
        Vector2D<int> windowedSize,
        bool resizable) => mode switch
        {
            WindowDisplayMode.Fullscreen => new(WindowState.Fullscreen, WindowBorder.Hidden, monitorOrigin, monitorSize),
            WindowDisplayMode.Borderless => new(WindowState.Normal, WindowBorder.Hidden, monitorOrigin, monitorSize),
            WindowDisplayMode.Windowed or _ => new(
                WindowState.Normal,
                resizable ? WindowBorder.Resizable : WindowBorder.Fixed,
                Centre(monitorOrigin, monitorSize, windowedSize),
                windowedSize),
        };
}
