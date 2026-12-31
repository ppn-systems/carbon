// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Feedback;

namespace Carbon.Desktop.Hud.Social.Duels;

/// <summary>One fighter's bar: the health that is left and the pale trail that follows a loss, both as shares.</summary>
internal struct DuelSide
{
    public float Share { get; private set; }

    public float Trail { get; private set; }

    /// <summary>Gets whether the share is the last one seen, because the fighter is out of view.</summary>
    public bool IsStale { get; private set; }

    public void Reset(float share)
    {
        this.Share = share;
        this.Trail = share;
        this.IsStale = false;
    }

    /// <summary>Takes what is seen of the fighter now; <see langword="null"/> keeps the last value and marks it stale.</summary>
    public void Step(float? share, float dt)
    {
        this.IsStale = share is null;
        this.Share = share ?? this.Share;
        this.Trail = MeterSmoothing.StepGhostRatio(this.Trail, this.Share, dt);
    }
}
