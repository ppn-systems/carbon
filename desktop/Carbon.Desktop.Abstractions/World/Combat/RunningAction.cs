// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.World.Combat;

/// <summary>
/// The action one actor is drawn doing, the own hero and everybody else alike: told that one starts and that a frame
/// passed, it says which it is, its combo step, how long a stroke is and how long it has left. It counts its own seconds.
/// </summary>
public sealed class RunningAction
{
    private AttackComboCounter _combo;
    private ActRun _run;
    private float _seconds;

    /// <summary>Gets the running action; <see cref="ActionAnimationKind.None"/> while there is none.</summary>
    public ActionAnimationKind Kind { get; private set; }

    /// <summary>Gets the combo step of the last action started (<see cref="AttackComboCounter"/>).</summary>
    public byte ComboStep { get; private set; }

    /// <summary>Gets the seconds of one stroke of the last action started; 0 before any was.</summary>
    public float DurationSeconds { get; private set; }

    /// <summary>Gets the seconds left of the running stroke, 0 while nothing runs.</summary>
    public float RemainingSeconds { get; private set; }

    /// <summary>Gets whether an action runs.</summary>
    public bool IsRunning => this.Kind != ActionAnimationKind.None && this.RemainingSeconds > 0f;

    /// <summary>Starts an action of <paramref name="kind"/> now; it takes the place of one that runs.</summary>
    public void Start(ActionAnimationKind kind)
    {
        this.Kind = kind;
        this.ComboStep = _combo.Next(kind, _seconds);
        this.DurationSeconds = ActionDurations.Seconds(kind, this.ComboStep);
        this.RemainingSeconds = this.DurationSeconds;
        _run = ActRun.Of(kind);
    }

    /// <summary>Takes one frame (<see cref="ActRun"/>).</summary>
    /// <param name="seconds">The frame's seconds.</param>
    /// <param name="walking">Whether the actor is drawn walking.</param>
    public void Advance(float seconds, bool walking)
    {
        _seconds += seconds;
        if (!this.IsRunning)
        {
            return;
        }

        this.RemainingSeconds = _run.Advance(this.Kind, this.RemainingSeconds, this.DurationSeconds, seconds, walking);
        if (this.RemainingSeconds <= 0f)
        {
            this.Stop();
        }
    }

    /// <summary>Ends the action at once; the combo goes on.</summary>
    public void Stop()
    {
        this.Kind = ActionAnimationKind.None;
        this.RemainingSeconds = 0f;
    }

    /// <summary>Starts a new combo chain (another character, a new world).</summary>
    public void ForgetCombo() => _combo.Reset();
}
