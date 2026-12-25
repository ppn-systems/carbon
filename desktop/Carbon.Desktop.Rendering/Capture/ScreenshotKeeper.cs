// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.IO;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Silk.NET.OpenGL;

namespace Carbon.Desktop.Rendering.Capture;

/// <summary>
/// Keeps the player's pictures: the key asks, the pixels are read at the end of that frame, encoding and writing run beside
/// the game, and a notice names the file or says that it could not be written.
/// </summary>
public sealed class ScreenshotKeeper(PictureFolder folder, TimeProvider? time = null)
{
    private readonly PictureFolder _folder = folder ?? throw new ArgumentNullException(nameof(folder));
    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private readonly ConcurrentQueue<HudNotice> _notices = new();
    private bool _asked;

    /// <summary>Gets the picture being written last; completed when none is.</summary>
    internal Task Writing { get; private set; } = Task.CompletedTask;

    /// <summary>Asks for a picture of the frame being drawn.</summary>
    public void Ask() => _asked = true;

    /// <summary>Takes the picture that was asked for, once the frame is drawn.</summary>
    public void AfterDraw(GL gl, int width, int height)
    {
        if (!_asked || width <= 0 || height <= 0)
        {
            return;
        }

        _asked = false;
        this.Keep(FrameReader.Read(gl, width, height));
    }

    /// <summary>Writes <paramref name="picture"/> beside the game, named after now.</summary>
    internal void Keep(FramePicture picture)
    {
        DateTime taken = _time.GetLocalNow().DateTime;
        // Behind the one before it, so two pictures of a second are numbered in the order they were taken.
        this.Writing = this.Writing.ContinueWith(_ => this.Write(picture, taken), TaskScheduler.Default);
    }

    /// <summary>Takes the notice of a picture that was written, or could not be.</summary>
    public bool TryTakeNotice(out HudNotice notice) => _notices.TryDequeue(out notice);

    private void Write(FramePicture picture, DateTime taken)
    {
        try
        {
            string name = _folder.Add(PngEncoder.Encode(in picture), taken);
            _notices.Enqueue(HudNotice.Success(GameText.Format("hud.screenshot.saved", new TextArg("file", name))));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            Console.Error.WriteLine($"[Screenshot] Could not write the picture: {ex.Message}");
            _notices.Enqueue(HudNotice.Error(GameText.Get("hud.screenshot.failed")));
        }
    }
}
