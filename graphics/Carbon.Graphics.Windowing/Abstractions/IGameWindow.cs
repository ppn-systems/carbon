// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.Windowing.Configuration;
using Carbon.Graphics.Windowing.Input;

namespace Carbon.Graphics.Windowing.Abstractions;

/// <summary>
/// Defines the lifecycle, presentation loop, and device management for the native client game window.
/// </summary>
public interface IGameWindow : IDisposable
{
    /// <summary>
    /// Gets the hardware graphics device created for this window's OpenGL context.
    /// Available after the window has loaded.
    /// </summary>
    IGraphicsDevice Device { get; }

    /// <summary>
    /// Gets the input state polling keyboard, mouse, and text inputs for this window.
    /// Available after the window has loaded.
    /// </summary>
    IInputState Input { get; }

    /// <summary>
    /// Gets the current framebuffer client width in pixels.
    /// </summary>
    int Width { get; }

    /// <summary>
    /// Gets the current framebuffer client height in pixels.
    /// </summary>
    int Height { get; }

    /// <summary>
    /// Gets a value indicating whether the window is minimized (iconified). Some platforms keep a non-zero size while
    /// minimized, so callers that skip rendering check this as well as a zero size.
    /// </summary>
    bool IsMinimized { get; }

    /// <summary>Gets whether the window has the input focus.</summary>
    bool IsFocused => true;

    /// <summary>
    /// Gets or sets the title bar caption text.
    /// </summary>
    string Title { get; set; }

    /// <summary>Gets the current display mode.</summary>
    WindowDisplayMode DisplayMode { get; }

    /// <summary>Gets the full mode the fullscreen shortcut enters from a window.</summary>
    WindowDisplayMode LastFullMode { get; }

    /// <summary>Gets the size the window has, or goes back to, when windowed.</summary>
    (int Width, int Height) WindowedSize { get; }

    /// <summary>Gets or sets whether presentation waits for the monitor.</summary>
    bool IsVSyncEnabled { get; set; }

    /// <summary>Gets or sets the frames per second cap used while VSync is off (0 for unlimited).</summary>
    int FrameCap { get; set; }

    /// <summary>Occurs after the display mode, VSync or the frame cap changed.</summary>
    event Action<IGameWindow>? DisplayChanged;

    /// <summary>Switches the display mode at once; a resize follows from the platform.</summary>
    void SetDisplayMode(WindowDisplayMode mode);

    /// <summary>Puts <paramref name="text"/> on the system clipboard; never throws.</summary>
    /// <returns><see langword="false"/> when the platform did not take it.</returns>
    bool TrySetClipboard(string text) => false;

    /// <summary>
    /// Requests the window to close and exit its presentation loop.
    /// </summary>
    void Close();
}
