// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.World.Combat;

/// <summary>
/// How a running action goes on from frame to frame, for the own hero and for others alike: a stroke that repeats starts
/// again, and an act that does not keep the legs ends once its actor walks away (ADR-135). It does not come back.
/// </summary>
public struct ActRun
{
    private int _strokesLeft;

    // The walking still seen when an act starts (another player's lags their stop) is not walking away from it.
    private bool _stood;

    /// <summary>Gets the run of a new action of <paramref name="kind"/>.</summary>
    public static ActRun Of(ActionAnimationKind kind) => new() { _strokesLeft = ActPicture.Strokes(kind) - 1 };

    /// <summary>Takes one frame and gets the seconds then left, 0 when the action is over.</summary>
    /// <param name="kind">The running action.</param>
    /// <param name="remaining">Seconds left before this frame.</param>
    /// <param name="duration">Seconds of one stroke.</param>
    /// <param name="dt">The frame's seconds.</param>
    /// <param name="walking">Whether the actor is drawn walking.</param>
    public float Advance(ActionAnimationKind kind, float remaining, float duration, float dt, bool walking)
    {
        _stood |= !walking;
        if (walking && _stood && ActPicture.IsAct(kind) && !ActPicture.KeepsLegs(kind))
        {
            _strokesLeft = 0;
            return 0f;
        }

        float left = remaining - dt;
        if (left > 0f)
        {
            return left;
        }

        if (_strokesLeft > 0)
        {
            _strokesLeft--;
            return duration;
        }

        return 0f;
    }
}
