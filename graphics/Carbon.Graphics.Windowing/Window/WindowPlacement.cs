// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Graphics.Windowing.Configuration;
using Silk.NET.Maths;
using Silk.NET.Windowing;

namespace Carbon.Graphics.Windowing.Window;

/// <summary>
/// The display mode of a window: the current and the last full mode, the size and place it goes back to when windowed, and
/// the application of <see cref="DisplayModeRules"/> to the native window.
/// </summary>
internal sealed class WindowPlacement
{
    private readonly IWindow _window;
    private readonly Func<IEnumerable<Rectangle<int>>> _connectedMonitors;
    private readonly bool _resizable;
    private readonly bool _clampSize;
    private Vector2D<int> _windowedSize;
    private Vector2D<int>? _windowedPosition;
    private bool _switching;

    /// <summary>Initializes a new instance of the <see cref="WindowPlacement"/> class; it applies nothing yet.</summary>
    /// <param name="window">The native window.</param>
    /// <param name="connectedMonitors">Gets the bounds of the monitors that are connected now.</param>
    /// <param name="settings">The configured mode, last full mode, windowed size and the two window switches.</param>
    public WindowPlacement(IWindow window, Func<IEnumerable<Rectangle<int>>> connectedMonitors, WindowSettings settings)
    {
        _window = window;
        _connectedMonitors = connectedMonitors;
        _resizable = settings.IsResizable;
        _clampSize = settings.ClampSizeToMonitor;
        _windowedSize = new Vector2D<int>(settings.Width, settings.Height);
        this.DisplayMode = settings.DisplayMode;
        this.LastFullMode = settings.DisplayMode != WindowDisplayMode.Windowed ? settings.DisplayMode
            : settings.LastFullMode != WindowDisplayMode.Windowed ? settings.LastFullMode
            : WindowDisplayMode.Borderless;
    }

    /// <summary>Gets the current display mode.</summary>
    public WindowDisplayMode DisplayMode { get; private set; }

    /// <summary>Gets the full mode the fullscreen shortcut enters from a window.</summary>
    public WindowDisplayMode LastFullMode { get; private set; }

    /// <summary>Gets the size the window has, or goes back to, when windowed.</summary>
    public (int Width, int Height) WindowedSize => (_windowedSize.X, _windowedSize.Y);

    /// <summary>Fits the window to its monitor, shows it and takes the configured mode. Call once it has its native window.</summary>
    public void Show()
    {
        if (_clampSize && _window.Monitor is { } monitor)
        {
            (int width, int height) = DisplayModeRules.ClampWindowSize(
                _windowedSize.X, _windowedSize.Y, monitor.VideoMode.Resolution ?? monitor.Bounds.Size);
            _windowedSize = new Vector2D<int>(width, height);
            _window.Size = _windowedSize;
        }

        _window.IsVisible = true;
        if (this.DisplayMode != WindowDisplayMode.Windowed)
        {
            this.Apply();
        }
    }

    /// <summary>Switches to <paramref name="mode"/>.</summary>
    /// <returns><see langword="false"/> when it is the current mode already.</returns>
    public bool TrySwitch(WindowDisplayMode mode)
    {
        if (mode == this.DisplayMode)
        {
            return false;
        }

        if (this.DisplayMode == WindowDisplayMode.Windowed && _window.IsInitialized && _window.WindowState == WindowState.Normal)
        {
            _windowedPosition = _window.Position;
        }

        this.DisplayMode = mode;
        if (mode != WindowDisplayMode.Windowed)
        {
            this.LastFullMode = mode;
        }

        if (_window.IsInitialized)
        {
            this.Apply();
        }

        return true;
    }

    /// <summary>Takes note of a resize: the size of a normal windowed window is the one to go back to.</summary>
    public void Resized(Vector2D<int> size)
    {
        if (!_switching && this.DisplayMode == WindowDisplayMode.Windowed && _window.WindowState == WindowState.Normal
            && size.X > 0 && size.Y > 0)
        {
            _windowedSize = size;
        }
    }

    private void Apply()
    {
        if (_window.Monitor is not { } monitor)
        {
            return;
        }

        Vector2D<int> resolution = monitor.VideoMode.Resolution ?? monitor.Bounds.Size;
        DisplayModePlan plan = DisplayModeRules.Plan(this.DisplayMode, monitor.Bounds.Origin, resolution, _windowedSize, _resizable);
        Vector2D<int> position = this.DisplayMode == WindowDisplayMode.Windowed && _windowedPosition is { } remembered
            && DisplayModeRules.IsTitleBarOnScreen(remembered, plan.Size.X, _connectedMonitors())
                ? remembered
                : plan.Position;

        // Sizes reported while switching belong to neither mode, so they are not remembered as the windowed one.
        _switching = true;
        try
        {
            // A fullscreen or maximised window keeps its own size, so leave that state before placing it.
            if (_window.WindowState != WindowState.Normal)
            {
                _window.WindowState = WindowState.Normal;
            }

            _window.WindowBorder = plan.Border;
            if (plan.State == WindowState.Fullscreen)
            {
                _window.WindowState = WindowState.Fullscreen;
            }
            else
            {
                _window.Size = plan.Size;
                _window.Position = position;
            }
        }
        finally
        {
            _switching = false;
        }
    }
}
