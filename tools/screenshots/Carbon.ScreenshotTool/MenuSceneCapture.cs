// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Rendering.Capture;
using Carbon.Graphics.Scenes.Abstractions;
using Carbon.Graphics.Scenes.Director;

namespace Carbon.ScreenshotTool;

/// <summary>
/// Headless capture of a menu scene for UI review (<c>CARBON_CAPTURE_SCENE</c>, ADR-023 D8; the screens are listed in <see cref="MenuCaptureScenes"/>):
/// once the scene is ready it renders a few frames, saves <see cref="ToolWords.ScreenshotPath"/>, then closes
/// the window when <see cref="AutomationOptions.AutoExit"/> is set.
/// </summary>
internal sealed class MenuSceneCapture
{
    private const int CaptureFrame = 20;
    private readonly ToolWords _words;
    private readonly bool _autoExit;
    private readonly bool _enabled;
    private int _readyFrames;
    private bool _captured;

    /// <summary>Initializes a new instance of the <see cref="MenuSceneCapture"/> class.</summary>
    /// <param name="words">The tool's own words.</param>
    /// <param name="autoExit">Whether the window closes after the picture.</param>
    /// <param name="sceneName">The name of the menu scene this hook is attached to.</param>
    public MenuSceneCapture(ToolWords words, bool autoExit, string sceneName)
    {
        ArgumentNullException.ThrowIfNull(words);
        _words = words;
        _autoExit = autoExit;
        _enabled = string.Equals(MenuCaptureScenes.SceneNameFor(words.CaptureScene), sceneName, StringComparison.Ordinal);
    }

    /// <summary>Gets whether this scene is the capture target.</summary>
    public bool IsEnabled => _enabled;

    /// <summary>Gets whether the picture was taken.</summary>
    public bool IsCaptured => _captured;

    /// <summary>Call at the end of <c>Render</c>, after everything is drawn.</summary>
    /// <param name="context">The scene context.</param>
    /// <param name="ready">Whether the scene shows its final content (e.g. the server list answered).</param>
    public void AfterRender(SceneContext context, bool ready)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!_enabled || !ready || !MenuCaptureScenes.Shows(_words.CaptureScene, (context.Scenes as SceneDirector)?.CurrentScene))
        {
            return;
        }

        _readyFrames++;
        if (!_captured && _readyFrames >= CaptureFrame)
        {
            _captured = true;
            try
            {
                ScreenshotCapture.Capture(context.Window.Device.Gl, context.Window.Width, context.Window.Height, _words.ScreenshotPath);
                Console.WriteLine($"[Screenshot] Saved capture to: {_words.ScreenshotPath} (drawn with {context.Window.Device.Capabilities.Version})");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
            {
                Console.WriteLine($"[Screenshot Error] {ex.Message}");
            }
        }

        if (_captured && _autoExit && _readyFrames >= CaptureFrame + 4)
        {
            context.Window.Close();
        }
    }
}
