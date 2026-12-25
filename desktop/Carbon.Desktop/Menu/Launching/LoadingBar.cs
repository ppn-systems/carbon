// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Menu.Launching;

/// <summary>
/// The progress shown while a local world starts, from 0 to 1: in each phase it is pulled towards a target it does not
/// pass and climbs at a steady step.
/// </summary>
internal sealed class LoadingBar
{
    public float Value { get; private set; }

    public bool IsFull => this.Value >= 1f;

    /// <summary>Moves the bar by one frame of <paramref name="phase"/>; a failed start leaves it where it is.</summary>
    public void Advance(LocalStartPhase phase, float dt)
    {
        switch (phase)
        {
            case LocalStartPhase.StartingHost:
                this.Ease(target: 0.45f, pull: 1.45f, step: 0.04f, dt);
                break;
            case LocalStartPhase.SigningIn:
                this.Ease(target: 0.72f, pull: 3.2f, step: 0.08f, dt);
                break;
            case LocalStartPhase.EnteringWorld:
                this.Ease(target: 0.92f, pull: 3.6f, step: 0.08f, dt);
                break;
            case LocalStartPhase.Entered:
                this.Ease(target: 1f, pull: 0f, step: 2.6f, dt);
                break;
            case LocalStartPhase.Failed:
            default:
                break;
        }
    }

    private void Ease(float target, float pull, float step, float dt) =>
        this.Value = MathF.Min(target, this.Value + ((target - this.Value) * MathF.Min(1f, dt * pull)) + (dt * step));
}
