// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.OpenGL.States;
using Carbon.Graphics.OpenGL.Textures;
using Carbon.Graphics.Scenes.Abstractions;
using Carbon.Graphics.Scenes.Transitions;
using Carbon.Graphics.Windowing.Abstractions;

namespace Carbon.Graphics.Scenes.Director;

/// <summary>
/// Holds the active scene, sequences the transition to the next one and dispatches each frame to it.
/// Zero heap allocation during normal frame simulation and rendering.
/// </summary>
public sealed class SceneDirector : ISceneDirector
{
    private readonly SceneTransition _transition = new();
    private readonly SceneContext _context;
    private Texture2D? _whitePixel;
    private bool _disposed;

    /// <summary>Gets the mounted scene, or null before the first one.</summary>
    public IScene? CurrentScene { get; private set; }

    /// <summary>
    /// Initializes a new instance of the <see cref="SceneDirector"/> class.
    /// </summary>
    /// <param name="window">The client game window.</param>
    /// <param name="camera">The primary 2D world camera.</param>
    public SceneDirector(IGameWindow window, Camera2D camera)
    {
        ArgumentNullException.ThrowIfNull(window, nameof(window));
        ArgumentNullException.ThrowIfNull(camera, nameof(camera));

        if (window.Width > 0 && window.Height > 0)
        {
            camera.ViewportSize = new Vector2(window.Width, window.Height);
        }

        _context = new SceneContext(window, camera, this);
    }

    /// <inheritdoc/>
    public void ChangeScene(IScene nextScene, SceneTransitionPayload? data = null, float transitionDuration = 0f)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(nextScene, nameof(nextScene));

        if (transitionDuration <= 0f)
        {
            this.PerformSwap(nextScene, data);
        }
        else
        {
            _transition.Start(
                SceneTransitionEffect.Fade,
                transitionDuration,
                ColorRgba.Black,
                () => this.PerformSwap(nextScene, data));
        }
    }

    /// <inheritdoc/>
    public void Update(double dt)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _transition.Update(dt);

        this.CurrentScene?.Update(_context, dt);
    }

    /// <inheritdoc/>
    public void Render(SpriteBatch spriteBatch, double dt)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(spriteBatch, nameof(spriteBatch));

        // A minimized or 0x0 window has no framebuffer to draw into: issue no GL work at all (Update keeps ticking).
        if (!_context.CanRender)
        {
            return;
        }

        this.CurrentScene?.Render(_context, spriteBatch, dt);

        if (_transition.IsActive && _transition.Alpha > 0.001f)
        {
            int width = _context.WindowWidth;
            int height = _context.WindowHeight;
            if (width > 0 && height > 0)
            {
                this.EnsureWhitePixel();
                if (_whitePixel is not null)
                {
                    Matrix4x4 proj = Matrix4x4.CreateOrthographicOffCenter(0f, width, height, 0f, -1f, 1f);
                    RectangleF screenBounds = new(0f, 0f, width, height);
                    spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: proj);
                    _transition.Render(spriteBatch, _whitePixel, screenBounds);
                    spriteBatch.End();
                }
            }
        }
    }

    /// <inheritdoc/>
    public void Resize(int width, int height)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (width > 0 && height > 0)
        {
            _context.Camera.ViewportSize = new Vector2(width, height);
        }

        this.CurrentScene?.Resize(_context, width, height);
    }

    private void PerformSwap(IScene nextScene, SceneTransitionPayload? data)
    {
        this.ReleaseScene();

        _context.TransitionData = data;
        if (_context.WindowWidth > 0 && _context.WindowHeight > 0)
        {
            _context.Camera.ViewportSize = new Vector2(_context.WindowWidth, _context.WindowHeight);
        }

        if (!nextScene.IsLoaded)
        {
            nextScene.Load(_context);
        }

        this.CurrentScene = nextScene;
        nextScene.Enter(_context);
    }

    private void ReleaseScene()
    {
        if (this.CurrentScene is not { } scene)
        {
            return;
        }

        scene.Leave(_context);
        scene.Unload(_context);
        scene.Dispose();
        this.CurrentScene = null;
    }

    private void EnsureWhitePixel()
    {
        if (_whitePixel is not null)
        {
            return;
        }

        if (_context.Device.IsActive &&
            _context.Device.Gl is { } gl &&
            _context.Device.StateCache is GlStateCache stateCache)
        {
            _whitePixel = new Texture2D(gl, stateCache, 1, 1, TextureFormat.Rgba8);
            _whitePixel.SetData([255, 255, 255, 255]);
        }
    }

    /// <summary>
    /// Unloads and disposes the mounted scene and the transition resources.
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        this.ReleaseScene();

        _whitePixel?.Dispose();
        _whitePixel = null;
        GC.SuppressFinalize(this);
    }
}
