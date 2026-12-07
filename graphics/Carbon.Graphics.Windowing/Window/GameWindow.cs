// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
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
    public bool IsVSyncEnabled
    {
        get => _silkWindow.VSync;
        set => _silkWindow.VSync = value;
    }

    /// <inheritdoc/>
    public bool IsClosing => _silkWindow.IsClosing;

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

        if (config.TargetFps > 0.0)
        {
            options.UpdatesPerSecond = config.TargetFps;
            options.FramesPerSecond = config.TargetFps;
        }

        options.WindowState = config.DisplayMode switch
        {
            WindowDisplayMode.Windowed => WindowState.Normal,
            WindowDisplayMode.Fullscreen => WindowState.Fullscreen,
            WindowDisplayMode.Borderless => WindowState.Maximized,
            _ => WindowState.Normal
        };

        options.WindowBorder = config.DisplayMode == WindowDisplayMode.Borderless
            ? WindowBorder.Hidden
            : (config.IsResizable ? WindowBorder.Resizable : WindowBorder.Fixed);

        // NativeAOT trims reflection-discovered platforms; register GLFW windowing and input statically.
        Silk.NET.Windowing.Window.ShouldLoadFirstPartyPlatforms(false);
        Silk.NET.Windowing.Glfw.GlfwWindowing.RegisterPlatform();
        Silk.NET.Input.InputWindowExtensions.ShouldLoadFirstPartyPlatforms(false);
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

    private void OnLoad()
    {
        if (_iconRgba is { Length: > 0 } && _iconWidth > 0 && _iconHeight > 0)
        {
            RawImage icon = new(_iconWidth, _iconHeight, new Memory<byte>(_iconRgba));
            _silkWindow.SetWindowIcon(ref icon);
        }

        GL gl = GL.GetApi(_silkWindow);
        _device = new GraphicsDevice(gl);
#if DEBUG
        _ = GlDebugOutput.TryEnable(gl);
#endif

        Silk.NET.Input.IInputContext silkInput = _silkWindow.CreateInput();
        _inputState = new InputState(silkInput);

        _device.SetViewport(0, 0, (uint)Math.Max(1, _silkWindow.Size.X), (uint)Math.Max(1, _silkWindow.Size.Y));

        this.Load?.Invoke(this);
    }

    private void OnUpdate(double dt)
    {
        _inputState?.Update();
        this.Update?.Invoke(this, dt);
    }

    private void OnRender(double dt) =>
        this.Render?.Invoke(this, dt);

    private void OnResize(Vector2D<int> size)
    {
        _device?.SetViewport(0, 0, (uint)Math.Max(1, size.X), (uint)Math.Max(1, size.Y));
        this.Resize?.Invoke(this, size.X, size.Y);
    }

    private void OnFocusChanged(bool focused) => this.FocusChanged?.Invoke(this, focused);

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
