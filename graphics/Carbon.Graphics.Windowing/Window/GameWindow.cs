// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Graphics.Windowing.Configuration;
using Carbon.Graphics.Windowing.Input;
using Silk.NET.Core;
using Silk.NET.Input;
using Silk.NET.Maths;
using Silk.NET.OpenGL;
using Silk.NET.Windowing;

namespace Carbon.Graphics.Windowing.Window;

/// <summary>
/// Concrete game window implementation powered by Silk.NET.Windowing and Silk.NET.OpenGL.
/// Orchestrates native window lifecycle, input polling, and graphics device initialization.
/// </summary>
public sealed class GameWindow : IGameWindow
{
    private readonly IWindow _silkWindow;
    private readonly byte[]? _iconRgba;
    private readonly int _iconWidth;
    private readonly int _iconHeight;
    private GraphicsDevice? _device;
    private InputState? _inputState;
    private bool _faultedInRunLoop;
    private readonly bool _resizable;
    private readonly bool _clampSize;
    private Vector2D<int> _windowedSize;
    private Vector2D<int>? _windowedPosition;
    private bool _isVSyncEnabled;
    private int _frameCap;
    private bool _switching;
    private bool _toggleRequested;
    private bool _disposed;

    /// <inheritdoc/>
    public IGraphicsDevice Device
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _device ?? throw new InvalidOperationException("GraphicsDevice is not initialized until the Load event fires.");
        }
    }

    /// <inheritdoc/>
    public IInputState Input
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _inputState ?? throw new InvalidOperationException("InputState is not initialized until the Load event fires.");
        }
    }

    /// <inheritdoc/>
    public int Width => _silkWindow.Size.X;

    /// <inheritdoc/>
    public int Height => _silkWindow.Size.Y;

    /// <inheritdoc/>
    public bool IsMinimized => _silkWindow.WindowState == WindowState.Minimized;

    /// <inheritdoc/>
    public string Title
    {
        get => _silkWindow.Title;
        set => _silkWindow.Title = value;
    }

    /// <inheritdoc/>
    public WindowDisplayMode DisplayMode { get; private set; }

    /// <inheritdoc/>
    public WindowDisplayMode LastFullMode { get; private set; }

    /// <inheritdoc/>
    public (int Width, int Height) WindowedSize => (_windowedSize.X, _windowedSize.Y);

    /// <inheritdoc/>
    public bool IsVSyncEnabled
    {
        get => _isVSyncEnabled;
        set
        {
            if (_isVSyncEnabled != value)
            {
                _isVSyncEnabled = value;
                this.ApplyFrameRate();
                this.DisplayChanged?.Invoke(this);
            }
        }
    }

    /// <inheritdoc/>
    public int FrameCap
    {
        get => _frameCap;
        set
        {
            if (_frameCap != value)
            {
                _frameCap = value;
                this.ApplyFrameRate();
                this.DisplayChanged?.Invoke(this);
            }
        }
    }

    /// <inheritdoc/>
    public event Action<IGameWindow>? DisplayChanged;

    /// <inheritdoc/>
    public event Action<IGameWindow>? Load;

    /// <inheritdoc/>
    public event Action<IGameWindow, double>? Update;

    /// <inheritdoc/>
    public event Action<IGameWindow, double>? Render;

    /// <inheritdoc/>
    public event Action<IGameWindow, int, int>? Resize;

    /// <inheritdoc/>
    public event Action<IGameWindow>? Closing;

    /// <inheritdoc/>
    public event Action<IGameWindow, bool>? FocusChanged;

    /// <summary>
    /// Initializes a new instance of the <see cref="GameWindow"/> class with custom or default settings.
    /// </summary>
    /// <param name="settings">Window configuration options.</param>
    public GameWindow(WindowSettings? settings = null)
    {
        WindowSettings config = settings ?? WindowSettings.Default;

        WindowOptions options = WindowOptions.Default;
        options.Title = config.Title;
        options.Size = new Vector2D<int>(config.Width, config.Height);
        options.VSync = config.IsVSyncEnabled;
#if DEBUG
        // A debug context so KHR_debug reports every failing GL call with its stack (GlDebugOutput).
        const ContextFlags contextFlags = ContextFlags.Debug;
#else
        const ContextFlags contextFlags = ContextFlags.Default;
#endif
        options.API = new GraphicsAPI(ContextAPI.OpenGL, ContextProfile.Core, contextFlags, new APIVersion(3, 3));
        options.Samples = config.Samples;

        double frameRate = DisplayModeRules.FrameRateLimit(config.IsVSyncEnabled, config.FrameCap);
        options.UpdatesPerSecond = frameRate;
        options.FramesPerSecond = frameRate;

        // The window is created as a window and takes its mode once the monitor is known (OnLoad).
        options.WindowBorder = config.IsResizable ? WindowBorder.Resizable : WindowBorder.Fixed;
        _resizable = config.IsResizable;
        _clampSize = config.ClampSizeToMonitor;
        _windowedSize = options.Size;
        _isVSyncEnabled = config.IsVSyncEnabled;
        _frameCap = config.FrameCap;
        this.DisplayMode = config.DisplayMode;
        this.LastFullMode = config.DisplayMode != WindowDisplayMode.Windowed ? config.DisplayMode
            : config.LastFullMode != WindowDisplayMode.Windowed ? config.LastFullMode
            : WindowDisplayMode.Borderless;

        // Defer showing the window until the native/executable icon is bound so the taskbar never caches GLFW's default icon.
        options.IsVisible = false;

        // NativeAOT trims reflection-discovered platforms; register GLFW windowing and input statically.
        Silk.NET.Windowing.Window.ShouldLoadFirstPartyPlatforms(false);
        Silk.NET.Windowing.Glfw.GlfwWindowing.RegisterPlatform();
        InputWindowExtensions.ShouldLoadFirstPartyPlatforms(false);
        Silk.NET.Input.Glfw.GlfwInput.RegisterPlatform();

        _silkWindow = Silk.NET.Windowing.Window.Create(options);
        _iconRgba = config.IconRgba;
        _iconWidth = config.IconWidth;
        _iconHeight = config.IconHeight;

        _silkWindow.Load += this.OnLoad;
        _silkWindow.Update += this.OnUpdate;
        _silkWindow.Render += this.OnRender;
        _silkWindow.Resize += this.OnResize;
        _silkWindow.Closing += this.OnClosing;
        _silkWindow.FocusChanged += this.OnFocusChanged;
    }

    /// <inheritdoc/>
    public void Run()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _faultedInRunLoop = false;
        try
        {
            _silkWindow.Run();
        }
        catch
        {
            _faultedInRunLoop = true;
            throw;
        }
    }

    /// <inheritdoc/>
    public void Close()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _silkWindow.Close();
    }

    /// <inheritdoc/>
    public void SetDisplayMode(WindowDisplayMode mode)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (mode == this.DisplayMode)
        {
            return;
        }

        if (this.DisplayMode == WindowDisplayMode.Windowed && _silkWindow.IsInitialized && _silkWindow.WindowState == WindowState.Normal)
        {
            _windowedPosition = _silkWindow.Position;
        }

        this.DisplayMode = mode;
        if (mode != WindowDisplayMode.Windowed)
        {
            this.LastFullMode = mode;
        }

        if (_silkWindow.IsInitialized)
        {
            this.ApplyDisplayMode();
        }

        this.DisplayChanged?.Invoke(this);
    }

    private void ApplyDisplayMode()
    {
        if (_silkWindow.Monitor is not { } monitor)
        {
            return;
        }

        Vector2D<int> resolution = monitor.VideoMode.Resolution ?? monitor.Bounds.Size;
        DisplayModePlan plan = DisplayModeRules.Plan(this.DisplayMode, monitor.Bounds.Origin, resolution, _windowedSize, _resizable);
        Vector2D<int> position = this.DisplayMode == WindowDisplayMode.Windowed && _windowedPosition is { } remembered
            && DisplayModeRules.IsTitleBarOnScreen(remembered, plan.Size.X, this.MonitorBounds())
                ? remembered
                : plan.Position;

        // Sizes reported while switching belong to neither mode, so they are not remembered as the windowed one.
        _switching = true;
        try
        {
            // A fullscreen or maximised window keeps its own size, so leave that state before placing it.
            if (_silkWindow.WindowState != WindowState.Normal)
            {
                _silkWindow.WindowState = WindowState.Normal;
            }

            _silkWindow.WindowBorder = plan.Border;
            if (plan.State == WindowState.Fullscreen)
            {
                _silkWindow.WindowState = WindowState.Fullscreen;
            }
            else
            {
                _silkWindow.Size = plan.Size;
                _silkWindow.Position = position;
            }
        }
        finally
        {
            _switching = false;
        }
    }

    private List<Rectangle<int>> MonitorBounds()
    {
        List<Rectangle<int>> bounds = [];
        foreach (IMonitor monitor in Silk.NET.Windowing.Monitor.GetMonitors(_silkWindow))
        {
            bounds.Add(new Rectangle<int>(monitor.Bounds.Origin, monitor.VideoMode.Resolution ?? monitor.Bounds.Size));
        }

        return bounds;
    }

    private void ApplyFrameRate()
    {
        double frameRate = DisplayModeRules.FrameRateLimit(_isVSyncEnabled, _frameCap);
        _silkWindow.UpdatesPerSecond = frameRate;
        _silkWindow.FramesPerSecond = frameRate;
        if (_silkWindow.IsInitialized)
        {
            _silkWindow.VSync = _isVSyncEnabled;
        }
    }

    private void OnShortcut() => _toggleRequested = true;

    private void OnLoad()
    {
        this.ApplyWindowIcon();
        if (_clampSize && _silkWindow.Monitor is { } monitor)
        {
            (int width, int height) = DisplayModeRules.ClampWindowSize(
                _windowedSize.X, _windowedSize.Y, monitor.VideoMode.Resolution ?? monitor.Bounds.Size);
            _windowedSize = new Vector2D<int>(width, height);
            _silkWindow.Size = _windowedSize;
        }

        _silkWindow.IsVisible = true;
        if (this.DisplayMode != WindowDisplayMode.Windowed)
        {
            this.ApplyDisplayMode();
        }

        GL gl = GL.GetApi(_silkWindow);
        _device = new GraphicsDevice(gl);
#if DEBUG
        _ = GlDebugOutput.TryEnable(gl);
#endif

        Silk.NET.Input.IInputContext silkInput = _silkWindow.CreateInput();
        _inputState = new InputState(silkInput);
        _inputState.FullscreenShortcutPressed += this.OnShortcut;

        _device.SetViewport(0, 0, (uint)Math.Max(1, _silkWindow.Size.X), (uint)Math.Max(1, _silkWindow.Size.Y));

        this.Load?.Invoke(this);
    }

    private void OnUpdate(double dt)
    {
        // Applied here, not inside the key callback that asked for it.
        if (_toggleRequested)
        {
            _toggleRequested = false;
            this.SetDisplayMode(DisplayModeRules.Toggle(this.DisplayMode, this.LastFullMode));
        }

        _inputState?.Update();
        this.Update?.Invoke(this, dt);
    }

    private void OnRender(double dt) =>
        this.Render?.Invoke(this, dt);

    private void OnResize(Vector2D<int> size)
    {
        _device?.SetViewport(0, 0, (uint)Math.Max(1, size.X), (uint)Math.Max(1, size.Y));
        if (!_switching && this.DisplayMode == WindowDisplayMode.Windowed && _silkWindow.WindowState == WindowState.Normal
            && size.X > 0 && size.Y > 0)
        {
            _windowedSize = size;
        }

        _inputState?.RefreshMousePosition();
        this.Resize?.Invoke(this, size.X, size.Y);
    }

    private void OnFocusChanged(bool focused) => this.FocusChanged?.Invoke(this, focused);

    private void OnClosing() => this.Closing?.Invoke(this);

    private void ApplyWindowIcon()
    {
        if (OperatingSystem.IsWindows() &&
            _silkWindow.Native?.Win32 is { Hwnd: nint hwnd } &&
            hwnd != 0 &&
            Win32WindowIcon.TryApplyFromExecutable(hwnd))
        {
            return;
        }

        if (_iconRgba is not { Length: > 0 } rgba || _iconWidth <= 0 || _iconHeight <= 0)
        {
            return;
        }

        // Provide small + standard sizes alongside the full source icon for platforms/hosts without a Win32 icon resource.
        Span<RawImage> icons =
        [
            DownsampleIcon(rgba, _iconWidth, _iconHeight, 16),
            DownsampleIcon(rgba, _iconWidth, _iconHeight, 32),
            DownsampleIcon(rgba, _iconWidth, _iconHeight, 48),
            new(_iconWidth, _iconHeight, new Memory<byte>(rgba)),
        ];
        _silkWindow.SetWindowIcon(icons);
    }

    private static RawImage DownsampleIcon(byte[] sourceRgba, int srcW, int srcH, int targetSize)
    {
        if (srcW <= targetSize || srcH <= targetSize)
        {
            return new RawImage(srcW, srcH, new Memory<byte>(sourceRgba));
        }

        byte[] dst = new byte[targetSize * targetSize * 4];
        for (int dy = 0; dy < targetSize; dy++)
        {
            int sy0 = dy * srcH / targetSize;
            int sy1 = Math.Max(sy0 + 1, (dy + 1) * srcH / targetSize);
            for (int dx = 0; dx < targetSize; dx++)
            {
                int sx0 = dx * srcW / targetSize;
                int sx1 = Math.Max(sx0 + 1, (dx + 1) * srcW / targetSize);
                int r = 0;
                int g = 0;
                int b = 0;
                int a = 0;
                int count = 0;
                for (int sy = sy0; sy < sy1; sy++)
                {
                    int rowOffset = sy * srcW * 4;
                    for (int sx = sx0; sx < sx1; sx++)
                    {
                        int p = rowOffset + (sx * 4);
                        int alpha = sourceRgba[p + 3];
                        r += sourceRgba[p] * alpha;
                        g += sourceRgba[p + 1] * alpha;
                        b += sourceRgba[p + 2] * alpha;
                        a += alpha;
                        count++;
                    }
                }

                int dstIdx = ((dy * targetSize) + dx) * 4;
                if (count > 0 && a > 0)
                {
                    dst[dstIdx] = (byte)(r / a);
                    dst[dstIdx + 1] = (byte)(g / a);
                    dst[dstIdx + 2] = (byte)(b / a);
                    dst[dstIdx + 3] = (byte)(a / count);
                }
            }
        }

        return new RawImage(targetSize, targetSize, new Memory<byte>(dst));
    }

    /// <summary>
    /// Releases the native window, graphics device, and input contexts.
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        _silkWindow.Load -= this.OnLoad;
        _silkWindow.Update -= this.OnUpdate;
        _silkWindow.Render -= this.OnRender;
        _silkWindow.Resize -= this.OnResize;
        _silkWindow.Closing -= this.OnClosing;
        _silkWindow.FocusChanged -= this.OnFocusChanged;

        _inputState?.Dispose();
        _device?.Dispose();

        if (!_faultedInRunLoop)
        {
            _silkWindow.Dispose();
        }
        else
        {
            try
            {
                _silkWindow.Close();
            }
            catch (InvalidOperationException)
            {
                // Silk.NET keeps its internal render-loop flag set when Run() unwinds via an exception;
                // skip Reset()/Dispose() so the original exception propagates unmasked.
            }
        }

        GC.SuppressFinalize(this);
    }
}
