// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Combat;

namespace Carbon.Desktop.Networking.Player;

/// <summary>
/// How the local player is posed right now: facing, aim, the running action and the flashes after a hit. Predicted by
/// actions and movement, struck by combat hits, and run down by the frame.
/// </summary>
internal sealed class LocalActionState
{
    private AttackComboCounter _combo;
    private ActionState _running = ActionState.None;
    private int _strokesLeft;

    /// <summary>Gets the running action.</summary>
    public ActionState Action
    {
        get => _running;
        set
        {
            _running = value;
            _strokesLeft = ActPicture.Strokes(value.Kind) - 1;
        }
    }

    /// <summary>Gets the seconds since the session started; combo chains and swings are timed by it.</summary>
    public float Clock { get; private set; }

    /// <summary>Gets or sets the seconds left of the drawn swing.</summary>
    public float SwingTimer { get; set; }

    /// <summary>Gets or sets the direction of the last attack.</summary>
    public Vector2 AimDirection { get; set; } = Vector2.UnitX;

    /// <summary>Gets or sets the direction the player faces.</summary>
    public Vector2 Facing { get; set; } = new(0f, 1f);

    /// <summary>Gets or sets the seconds left of the hit flash.</summary>
    public float HitFlashTimer { get; set; }

    /// <summary>Gets or sets the seconds left of the red vignette after a hit.</summary>
    public float VignetteTimer { get; set; }

    /// <summary>Gets the combo step of a new action of <paramref name="kind"/>.</summary>
    public byte NextComboStep(ActionAnimationKind kind) => _combo.Next(kind, this.Clock);

    /// <summary>Runs the swing and hit flashes down by one frame.</summary>
    public void TickTimers(float fdt)
    {
        this.Clock += fdt;
        if (this.SwingTimer > 0f)
        {
            this.SwingTimer = MathF.Max(0f, this.SwingTimer - fdt);
        }

        if (this.HitFlashTimer > 0f)
        {
            this.HitFlashTimer = MathF.Max(0f, this.HitFlashTimer - fdt);
        }

        if (this.VignetteTimer > 0f)
        {
            this.VignetteTimer = MathF.Max(0f, this.VignetteTimer - fdt);
        }
    }

    /// <summary>
    /// Runs the current action down by one frame. A stroke that repeats starts again, and walking away ends it.
    /// </summary>
    /// <param name="fdt">The frame's seconds.</param>
    /// <param name="walking">Whether the player is asking to move.</param>
    public void TickAction(float fdt, bool walking)
    {
        if (!_running.IsActive)
        {
            return;
        }

        if (walking && ActPicture.Strokes(_running.Kind) > 1)
        {
            this.Action = ActionState.None;
            return;
        }

        float rem = _running.RemainingSeconds - fdt;
        if (rem > 0f)
        {
            _running = _running with { RemainingSeconds = rem };
        }
        else if (_strokesLeft > 0)
        {
            _strokesLeft--;
            _running = _running with { RemainingSeconds = _running.DurationSeconds };
        }
        else
        {
            this.Action = ActionState.None;
        }
    }

    /// <summary>Faces down and drops the flashes and the action, as on entering a world.</summary>
    public void Reset()
    {
        this.HitFlashTimer = 0f;
        this.VignetteTimer = 0f;
        this.Action = ActionState.None;
    }

    /// <summary>Starts a new combo chain.</summary>
    public void ResetCombo() => _combo.Reset();
}
