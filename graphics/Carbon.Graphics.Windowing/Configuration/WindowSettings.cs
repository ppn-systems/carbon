// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.OpenGL.Abstractions;

namespace Carbon.Graphics.Windowing.Configuration;

/// <summary>
/// Defines creation and presentation settings for configuring the native game window.
/// </summary>
public sealed class WindowSettings
{
    /// <summary>
    /// Gets or sets the window title bar caption.
    /// </summary>
    public string Title { get; set; } = "Carbon Engine";

    /// <summary>
    /// Gets or sets the horizontal resolution width in pixels.
    /// </summary>
    public int Width { get; set; } = 1280;

    /// <summary>
    /// Gets or sets the vertical resolution height in pixels.
    /// </summary>
    public int Height { get; set; } = 720;

    /// <summary>
    /// Gets or sets a value indicating whether vertical synchronization (VSync) is enabled to prevent screen tearing.
    /// </summary>
    public bool IsVSyncEnabled { get; set; } = true;

    /// <summary>
    /// Gets or sets the window display mode (Windowed, Borderless, Fullscreen).
    /// </summary>
    public WindowDisplayMode DisplayMode { get; set; } = WindowDisplayMode.Windowed;

    /// <summary>
    /// Gets or sets the full mode the fullscreen shortcut enters from a window.
    /// </summary>
    public WindowDisplayMode LastFullMode { get; set; } = WindowDisplayMode.Borderless;

    /// <summary>
    /// Gets or sets a value indicating whether <see cref="Width"/> and <see cref="Height"/> are fitted to the monitor
    /// (<c>MonitorRules.ClampWindowSize</c>); off for a size the caller insists on, as tools do.
    /// </summary>
    public bool ClampSizeToMonitor { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the user is permitted to resize the window.
    /// </summary>
    public bool IsResizable { get; set; } = true;

    /// <summary>
    /// Gets or sets the frames per second cap used while VSync is off (0 for unlimited).
    /// </summary>
    public int FrameCap { get; set; }

    /// <summary>
    /// Gets or sets the OpenGL profile of the window's context (ADR-221 D6).
    /// </summary>
    public GraphicsProfile Profile { get; set; } = GraphicsProfile.Core33;

    /// <summary>
    /// Gets or sets the multi-sample anti-aliasing (MSAA) sample count (0 for none).
    /// </summary>
    public int Samples { get; set; }

    /// <summary>
    /// Gets or sets the optional window icon RGBA pixel buffer (top-left origin, 4 bytes per pixel).
    /// </summary>
    public byte[]? IconRgba { get; set; }

    /// <summary>
    /// Gets or sets the width in pixels of <see cref="IconRgba"/>.
    /// </summary>
    public int IconWidth { get; set; }

    /// <summary>
    /// Gets or sets the height in pixels of <see cref="IconRgba"/>.
    /// </summary>
    public int IconHeight { get; set; }

    /// <summary>
    /// Gets default standard 720p window configuration settings.
    /// </summary>
    public static WindowSettings Default => new();
}
