// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Rift;

/// <summary>Leaving a run cannot be taken back, so the first press asks and a second one soon after leaves.</summary>
internal sealed class LeaveConfirm
{
    /// <summary>A second press sooner than this is the same double click and does nothing.</summary>
    public const double MinSeconds = 0.4;

    /// <summary>How long the question stays.</summary>
    public const double MaxSeconds = 4.0;

    private double _askedAt = double.NegativeInfinity;

    /// <summary>Gets whether the question is on screen at <paramref name="now"/> (monotonic seconds).</summary>
    public bool IsAsking(double now) => now - _askedAt <= MaxSeconds;

    /// <summary>Takes a press; returns <see langword="true"/> when it confirms.</summary>
    public bool Press(double now)
    {
        if (!this.IsAsking(now))
        {
            _askedAt = now;
            return false;
        }

        if (now - _askedAt < MinSeconds)
        {
            return false;
        }

        _askedAt = double.NegativeInfinity;
        return true;
    }
}
