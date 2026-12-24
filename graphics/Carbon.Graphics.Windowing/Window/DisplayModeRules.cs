// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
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

    /// <summary>The height kept above a windowed window for its title bar.</summary>
    public const int TitleBarHeight = 32;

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

    /// <summary>
    /// Gets whether the middle of the title bar of a window at <paramref name="position"/> lies on one of
    /// <paramref name="monitors"/>, so that the window can still be reached there.
    /// </summary>
    /// <param name="position">Client area origin in screen coordinates.</param>
    /// <param name="width">Client area width.</param>
    /// <param name="monitors">The bounds of the monitors that are connected now.</param>
    public static bool IsTitleBarOnScreen(Vector2D<int> position, int width, IEnumerable<Rectangle<int>> monitors)
    {
        ArgumentNullException.ThrowIfNull(monitors);
        int x = position.X + (width / 2);
        int y = position.Y - (TitleBarHeight / 2);
        foreach (Rectangle<int> monitor in monitors)
        {
            if (x >= monitor.Origin.X && x < monitor.Origin.X + monitor.Size.X
                && y >= monitor.Origin.Y && y < monitor.Origin.Y + monitor.Size.Y)
            {
                return true;
            }
        }

        return false;
    }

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
            WindowDisplayMode.Windowed or _ => Windowed(monitorOrigin, monitorSize, windowedSize, resizable),
        };

    // Centred, but below the room for the title bar: a window as high as the monitor gives that height up.
    private static DisplayModePlan Windowed(Vector2D<int> origin, Vector2D<int> monitor, Vector2D<int> size, bool resizable)
    {
        Vector2D<int> fitted = new(size.X, Math.Min(size.Y, monitor.Y - TitleBarHeight));
        Vector2D<int> position = new(
            origin.X + Math.Max(0, (monitor.X - fitted.X) / 2),
            origin.Y + Math.Max(TitleBarHeight, (monitor.Y - fitted.Y) / 2));
        return new(WindowState.Normal, resizable ? WindowBorder.Resizable : WindowBorder.Fixed, position, fitted);
    }
}
