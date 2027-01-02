// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Rendering.Capture;
using Carbon.Graphics.Scenes.Abstractions;
using Carbon.Graphics.Windowing.Abstractions;

namespace Carbon.ScreenshotTool;

/// <summary>
/// The screenshot tool's schedule for the world scene (<c>tools/screenshots</c>): one capture once the world has settled
/// (later when the scene still waits for something, e.g. a trader window), then <see cref="AutomationOptions.CaptureFrames"/>
/// consecutive frames, then the window closes when <see cref="AutomationOptions.AutoExit"/> is set (after the frame-stats
/// window too, <see cref="AutomationOptions.FrameStatsFrames"/>).
/// </summary>
/// <param name="options">Desktop options.</param>
/// <param name="words">The tool's own words.</param>
internal sealed class AutoCapture(AutomationOptions options, ToolWords words)
{
    /// <summary>First frame the capture may happen on.</summary>
    private const int FirstFrame = 20;

    private readonly AutomationOptions _options = options ?? throw new ArgumentNullException(nameof(options));
    private readonly ToolWords _words = words ?? throw new ArgumentNullException(nameof(words));
    private int _capturedAtFrame = -1;
    private int _dueAtFrame = -1;
    private bool _failed;

    /// <summary>Gets how many frames <paramref name="frame"/> lies after the shot; 0 before it.</summary>
    public int FramesSince(int frame) => _capturedAtFrame < 0 ? 0 : Math.Max(0, frame - _capturedAtFrame + 1);

    /// <summary>Runs after each rendered frame: captures, captures the frame sequence, or closes the window when done.</summary>
    /// <param name="context">Scene context.</param>
    /// <param name="frame">Frames rendered so far.</param>
    /// <param name="waiting">Whether the scene still waits for something the capture should show.</param>
    /// <param name="missing">Asked once, when the shot is due: what the scene does not show, or <see langword="null"/>.</param>
    public void AfterFrame(SceneContext context, int frame, bool waiting, Func<string?> missing)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(missing);
        if (_failed)
        {
            return;
        }

        if (_capturedAtFrame < 0)
        {
            if (frame >= FirstFrame && !waiting)
            {
                _dueAtFrame = _dueAtFrame < 0 ? frame : _dueAtFrame;
                if (frame < _dueAtFrame + _words.Settle)
                {
                    return;
                }

                if (missing() is { } reason)
                {
                    _failed = true;
                    MissingScene.Report(_words, reason);
                    context.Window.Close();
                    return;
                }

                _capturedAtFrame = frame;
                Capture(context.Window, _words.ScreenshotPath);
            }

            return;
        }

        if (frame > _capturedAtFrame && frame <= _capturedAtFrame + _options.CaptureFrames)
        {
            string path = Path.Combine(
                Path.GetDirectoryName(_words.ScreenshotPath) ?? string.Empty,
                $"{Path.GetFileNameWithoutExtension(_words.ScreenshotPath)}_{frame - _capturedAtFrame:D3}.bmp");
            ScreenshotCapture.Capture(context.Device.Gl, context.WindowWidth, context.WindowHeight, path);
        }
        else if (_options.AutoExit && frame >= _capturedAtFrame + 5 + Math.Max(_options.CaptureFrames, _options.FrameStatsFrames))
        {
            context.Window.Close();
        }
    }

    /// <summary>Saves the current frame to <paramref name="filePath"/>, logging instead of throwing on I/O errors.</summary>
    /// <param name="window">Window to read back.</param>
    /// <param name="filePath">Destination file.</param>
    public static void Capture(IGameWindow window, string filePath)
    {
        ArgumentNullException.ThrowIfNull(window);
        try
        {
            ScreenshotCapture.Capture(window.Device.Gl, window.Width, window.Height, filePath);
            Console.WriteLine($"[Screenshot] Saved capture to: {filePath} (drawn with {window.Device.Capabilities.Version})");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            Console.WriteLine($"[Screenshot Error] {ex.Message}");
        }
    }
}
