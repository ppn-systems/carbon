// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.Scenes.Abstractions;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Graphics.Scenes.Transitions;

namespace Carbon.Graphics.Scenes.Director;

/// <summary>
/// Provides ambient context, hardware devices, input managers, camera matrices, and state machine controls to scenes.
/// Eliminates dependency on static global singletons.
/// </summary>
public sealed class SceneContext
{
    /// <summary>
    /// Gets the native game window wrapping lifecycle and presentation.
    /// </summary>
    public IGameWindow Window { get; }

    /// <summary>
    /// Gets the active OpenGL graphics device.
    /// </summary>
    public IGraphicsDevice Device => this.Window.Device;

    /// <summary>
    /// Gets the hardware input state polling keyboard, mouse, and character text events.
    /// </summary>
    public IInputState Input => this.Window.Input;

    /// <summary>
    /// Gets the primary 2D world camera controlling viewports and coordinate transformations.
    /// </summary>
    public Camera2D Camera { get; }

    /// <summary>
    /// Gets the scene stack orchestrating transitions and modal stacking.
    /// </summary>
    public ISceneDirector Scenes { get; }

    /// <summary>
    /// Gets the payload data passed from the preceding scene during transition, or null.
    /// </summary>
    public SceneTransitionPayload? TransitionData { get; internal set; }

    /// <summary>
    /// Gets the current window framebuffer client width in pixels.
    /// </summary>
    public int WindowWidth => this.Window.Width;

    /// <summary>
    /// Gets the current window framebuffer client height in pixels.
    /// </summary>
    public int WindowHeight => this.Window.Height;

    /// <summary>
    /// Gets a value indicating whether a frame can be drawn: the window is not minimized and its framebuffer is not
    /// empty. While this is false nothing is rendered (scenes keep updating, so networking and simulation tick on).
    /// </summary>
    public bool CanRender => !this.Window.IsMinimized && this.Window.Width > 0 && this.Window.Height > 0;

    /// <summary>
    /// Initializes a new instance of the <see cref="SceneContext"/> class.
    /// </summary>
    /// <param name="window">The client game window.</param>
    /// <param name="camera">The 2D world camera.</param>
    /// <param name="scenes">The scene stack.</param>
    public SceneContext(IGameWindow window, Camera2D camera, ISceneDirector scenes)
    {
        this.Window = window ?? throw new ArgumentNullException(nameof(window));
        this.Camera = camera ?? throw new ArgumentNullException(nameof(camera));
        this.Scenes = scenes ?? throw new ArgumentNullException(nameof(scenes));
    }
}
