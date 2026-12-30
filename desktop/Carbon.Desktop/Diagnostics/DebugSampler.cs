// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Settings;

namespace Carbon.Desktop.Diagnostics;

/// <summary>
/// Times the frames and says when the debug panel takes its facts again, at most four times a second, with what one frame
/// drew: the device's counters run on, so a frame is what was counted since the panel last ended.
/// </summary>
internal sealed class DebugSampler
{
    private const double RefreshSeconds = 0.25;

    private readonly FramePace _pace = new();
    private double _due;
    private long _drawsAfter;
    private long _verticesAfter;
    private bool _counted;

    /// <summary>Times a frame, whether or not the panel shows.</summary>
    public void Time(double seconds) => _pace.Add(seconds);

    /// <summary>The panel is not shown: what it counted last is of no use when it shows again.</summary>
    public void Forget()
    {
        _counted = false;
        _due = 0d;
    }

    /// <summary>Before the panel draws: gets <see langword="true"/> and a sample when the facts are due.</summary>
    public bool TryTake(double seconds, long drawCalls, long vertices, bool inWorld, GraphicsQuality quality, out DebugSample sample)
    {
        _due -= seconds;
        if (_due > 0d && _counted)
        {
            sample = default;
            return false;
        }

        _due = RefreshSeconds;
        sample = new DebugSample(
            _pace.Fps,
            _pace.WorstMs,
            _counted ? drawCalls - _drawsAfter : 0L,
            _counted ? vertices - _verticesAfter : 0L,
            inWorld,
            quality);
        return true;
    }

    /// <summary>After the panel drew: the device's counters as they stand.</summary>
    public void Drawn(long drawCalls, long vertices)
    {
        _drawsAfter = drawCalls;
        _verticesAfter = vertices;
        _counted = true;
    }
}
