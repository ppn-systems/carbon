// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;

using Carbon.ScreenshotTool.Drivers;

namespace Carbon.ScreenshotTool.Previews;

/// <summary>
/// A moment started on a known frame, with the shot <c>CARBON_PREVIEW_AGE</c> seconds into it (frames are 1/15 s under
/// <c>CARBON_CAPTURE_FRAMES</c>).
/// </summary>
/// <param name="seed">What the preview is made from.</param>
internal abstract class MomentPreview(PreviewSeed seed) : UiPreview
{
    private const int StartFrame = 40;
    private const float SettledAge = 2f;

    private readonly int _shotFrame = StartFrame + (int)MathF.Round(
        (float.TryParse(seed.Words.PreviewAge, CultureInfo.InvariantCulture, out float seconds) ? seconds : SettledAge) * 15f);

    private bool _started;

    public override string? Failure => _started ? null : $"the '{seed.Name}' moment never started";

    public override bool IsCaptureWaiting(in CaptureFrame view) => view.Frame < _shotFrame;

    public override void Update(int frame)
    {
        if (frame >= StartFrame && (!_started || this.IsStagedEveryFrame))
        {
            _started = this.TryStart();
        }
    }

    /// <summary>Gets whether the moment is staged anew in every frame, so that a countdown in it stands still.</summary>
    protected virtual bool IsStagedEveryFrame => false;

    /// <summary>Starts the moment; returns <see langword="false"/> to be asked again next frame.</summary>
    protected abstract bool TryStart();
}
