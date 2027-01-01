// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Graphics.Windowing.Configuration;
using Carbon.Graphics.Windowing.Input;
using Carbon.Graphics.Windowing.Silk.Input;
using Carbon.Graphics.Windowing.Window;
using Silk.NET.Input;
using Silk.NET.Input.Glfw;
using Silk.NET.Maths;
using Silk.NET.OpenGL;
using Silk.NET.Windowing;
using Silk.NET.Windowing.Glfw;
using SilkMonitor = Silk.NET.Windowing.Monitor;
using SilkWindow = Silk.NET.Windowing.Window;

namespace Carbon.Graphics.Windowing.Silk.Window;

/// <summary>
/// Concrete game window implementation powered by Silk.NET.Windowing and Silk.NET.OpenGL.
/// Orchestrates native window lifecycle, input polling, and graphics device initialization.
/// </summary>
public sealed class GameWindow : IGameWindow
{
    private readonly IWindow _silkWindow;
    private readonly WindowPlacement _placement;
    private readonly WindowIcon _icon;
    private readonly GraphicsProfile _profile;
    private GraphicsDevice? _device;
    private InputState? _inputState;
    private bool _faultedInRunLoop;
    private bool _isVSyncEnabled;
    private int _frameCap;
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
    public bool IsFocused { get; private set; } = true;

    /// <inheritdoc/>
    public string Title
    {
        get => _silkWindow.Title;
        set => _silkWindow.Title = value;
    }

    /// <inheritdoc/>
    public WindowDisplayMode DisplayMode => _placement.DisplayMode;

    /// <inheritdoc/>
    public WindowDisplayMode LastFullMode => _placement.LastFullMode;

    /// <inheritdoc/>
    public (int Width, int Height) WindowedSize => _placement.WindowedSize;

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
        _profile = config.Profile;
        options.API = ContextOf(_profile, contextFlags);
        options.Samples = config.Samples;

        double frameRate = DisplayModeRules.FrameRateLimit(config.IsVSyncEnabled, config.FrameCap);
        options.UpdatesPerSecond = frameRate;
        options.FramesPerSecond = frameRate;

        // The window is created as a window and takes its mode once the monitor is known (OnLoad).
        options.WindowBorder = config.IsResizable ? WindowBorder.Resizable : WindowBorder.Fixed;
        _isVSyncEnabled = config.IsVSyncEnabled;
        _frameCap = config.FrameCap;

        // Defer showing the window until the native/executable icon is bound so the taskbar never caches GLFW's default icon.
        options.IsVisible = false;

        // NativeAOT trims reflection-discovered platforms; register GLFW windowing and input statically.
        SilkWindow.ShouldLoadFirstPartyPlatforms(false);
        GlfwWindowing.RegisterPlatform();
        InputWindowExtensions.ShouldLoadFirstPartyPlatforms(false);
        GlfwInput.RegisterPlatform();

        _silkWindow = SilkWindow.Create(options);
        _placement = new WindowPlacement(_silkWindow, this.MonitorBounds, config);
        _icon = new WindowIcon(config.IconRgba, config.IconWidth, config.IconHeight);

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
    public bool TrySetClipboard(string text) => !_disposed && (_inputState?.TrySetClipboard(text) ?? false);

    /// <inheritdoc/>
    public void SetDisplayMode(WindowDisplayMode mode)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_placement.TrySwitch(mode))
        {
            this.DisplayChanged?.Invoke(this);
        }
    }

    // ES knows no core or compatibility profile; the windowing library ignores the word for it.
    private static GraphicsAPI ContextOf(GraphicsProfile profile, ContextFlags flags)
    {
        (int major, int minor) = GraphicsProfileRules.ContextVersion(profile);
        ContextAPI api = profile == GraphicsProfile.Es30 ? ContextAPI.OpenGLES : ContextAPI.OpenGL;
        return new GraphicsAPI(api, ContextProfile.Core, flags, new APIVersion(major, minor));
    }

    private List<Rectangle<int>> MonitorBounds()
    {
        List<Rectangle<int>> bounds = [];
        foreach (IMonitor monitor in SilkMonitor.GetMonitors(_silkWindow))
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
        _icon.Apply(_silkWindow);
        _placement.Show();

        GL gl = GL.GetApi(_silkWindow);
        _device = new GraphicsDevice(gl, _profile);
#if DEBUG
        if (GraphicsProfileRules.HasDebugOutput(_profile))
        {
            _ = GlDebugOutput.TryEnable(gl);
        }
#endif

        IInputContext silkInput = _silkWindow.CreateInput();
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
        _placement.Resized(size);
        _inputState?.RefreshMousePosition();
        this.Resize?.Invoke(this, size.X, size.Y);
    }

    private void OnFocusChanged(bool focused)
    {
        this.IsFocused = focused;
        this.FocusChanged?.Invoke(this, focused);
    }

    private void OnClosing() => this.Closing?.Invoke(this);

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
