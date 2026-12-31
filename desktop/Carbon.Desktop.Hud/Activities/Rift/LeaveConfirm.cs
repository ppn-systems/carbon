// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Hud;

namespace Carbon.Desktop.Hud.Activities.Rift;

/// <summary>Leaving a run cannot be taken back, so the first press asks and a second one soon after leaves.</summary>
internal sealed class LeaveConfirm
{
    /// <summary>How long the question stays.</summary>
    public const double MaxSeconds = 4.0;

    private readonly AskFirst<bool> _ask = new(MaxSeconds);

    /// <summary>Gets whether the question is on screen at <paramref name="now"/> (monotonic seconds).</summary>
    public bool IsAsking(double now) => _ask.IsAsking(now);

    /// <summary>Takes a press; returns <see langword="true"/> when it confirms.</summary>
    public bool Press(double now) => _ask.Press(true, now);
}
