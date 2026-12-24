// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Rendering.Capture;
using Carbon.Graphics.Scenes.Director;
using Carbon.Graphics.Windowing.Abstractions;

namespace Carbon.ScreenshotTool;

/// <summary>
/// The screenshot tool's schedule for the world scene (<c>tools/screenshots</c>): one capture once the world has settled
/// (later when the scene still waits for something, e.g. a trader window), then <see cref="DesktopOptions.CaptureFrames"/>
/// consecutive frames, then the window closes when <see cref="DesktopOptions.AutoExit"/> is set (after the frame-stats
/// window too, <see cref="DesktopOptions.FrameStatsFrames"/>).
/// </summary>
/// <param name="options">Desktop options.</param>
internal sealed class AutoCapture(DesktopOptions options)
{
    /// <summary>First frame the capture may happen on.</summary>
    private const int FirstFrame = 20;

    private readonly DesktopOptions _options = options ?? throw new ArgumentNullException(nameof(options));
    private int _capturedAtFrame = -1;
    private bool _failed;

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
                if (missing() is { } reason)
                {
                    _failed = true;
                    MissingScene.Report(_options, reason);
                    context.Window.Close();
                    return;
                }

                _capturedAtFrame = frame;
                Capture(context.Window, _options.ScreenshotPath);
            }

            return;
        }

        if (frame > _capturedAtFrame && frame <= _capturedAtFrame + _options.CaptureFrames)
        {
            string path = Path.Combine(
                Path.GetDirectoryName(_options.ScreenshotPath) ?? string.Empty,
                $"{Path.GetFileNameWithoutExtension(_options.ScreenshotPath)}_{frame - _capturedAtFrame:D3}.bmp");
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
            Console.WriteLine($"[Screenshot] Saved capture to: {filePath}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            Console.WriteLine($"[Screenshot Error] {ex.Message}");
        }
    }
}
