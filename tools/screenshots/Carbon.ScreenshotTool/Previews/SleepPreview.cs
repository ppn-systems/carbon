// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using Carbon.Contracts.Maps.Days;
using Carbon.Contracts.Maps.Days.S2C;
using Carbon.Desktop.Networking.World;
using Carbon.ScreenshotTool.Drivers;

namespace Carbon.ScreenshotTool.Previews;

/// <summary>
/// <c>sleep:&lt;state&gt;</c> (ADR-200): the hero rests and is told what a server would push, the state named after the
/// prefix. <c>Morning</c> dozes first, so the shot <c>CARBON_PREVIEW_AGE</c> seconds after it shows the dawn brightening.
/// </summary>
/// <param name="seed">What the preview is made from.</param>
internal sealed class SleepPreview(PreviewSeed seed) : UiPreview
{
    private const int RestFrame = 10;
    private const int StartFrame = 40;
    private const int DozeFrames = 15;

    private readonly int _shotFrame = StartFrame + (int)MathF.Round(
        (float.TryParse(seed.Words.PreviewAge, CultureInfo.InvariantCulture, out float seconds) ? seconds : 2f) * 15f);

    private readonly NightSleepState _state = Enum.Parse<NightSleepState>(seed.Argument, ignoreCase: true);

    private bool _told;

    public override string? Failure => _told ? null : $"the '{seed.Name}' state was never told";

    public override bool IsCaptureWaiting(in CaptureFrame view) =>
        view.Frame < _shotFrame + (_state == NightSleepState.Morning ? DozeFrames : 0);

    public override void Update(int frame)
    {
        if (frame == RestFrame)
        {
            _ = seed.Session.Growth.TryToggleRest();
        }

        if (_state != NightSleepState.Morning)
        {
            if (frame == StartFrame)
            {
                this.Tell(_state);
            }
        }
        else if (frame == StartFrame)
        {
            this.Tell(NightSleepState.Dozing);
        }
        else if (frame == StartFrame + DozeFrames)
        {
            this.Tell(NightSleepState.Morning);
        }
    }

    private void Tell(NightSleepState state)
    {
        using NightSleepChangedEvent packet = new() { State = state };
        ((NightSleepSession)seed.Session.Pose.Sleep).OnNightSleepChangedEvent(packet);
        _told = true;
    }
}
