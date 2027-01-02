// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.World.Combat;
using Carbon.App.Abstractions.World.Ports;

namespace Carbon.App.Networking.Player;

/// <summary>
/// How the local player is posed right now: facing, aim, the running action and the flashes after a hit. Predicted by
/// actions and movement, struck by combat hits, and run down by the frame.
/// </summary>
internal sealed class LocalActionState(IHeroSleep sleep) : IHeroPose
{
    /// <inheritdoc/>
    public IHeroSleep Sleep { get; } = sleep ?? throw new ArgumentNullException(nameof(sleep));

    private readonly RunningAction _running = new();
    private Vector2 _strikeAim;
    private uint _itemId;
    private float _impactDistance;
    private bool _onTile;
    private bool _mends;

    /// <summary>Gets the running action.</summary>
    public ActionState Action => _running.IsRunning
        ? new ActionState(
            _running.Kind, _running.DurationSeconds, _running.RemainingSeconds, _strikeAim, _itemId, _running.ComboStep,
            _impactDistance, _onTile, _mends)
        : ActionState.None;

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

    /// <summary>
    /// Starts an action of <paramref name="kind"/>, turned to <paramref name="aim"/>, a unit vector.
    /// </summary>
    /// <param name="kind">Action kind.</param>
    /// <param name="aim">Where the hero turns and strikes.</param>
    /// <param name="heldItemId">The item in the hand.</param>
    /// <param name="impactDistance">How far along the aim a ground skill lands.</param>
    /// <param name="onTile">Whether it is done to a tile.</param>
    /// <param name="mends">Whether the hammer mends something worn.</param>
    public void Begin(ActionAnimationKind kind, Vector2 aim, uint heldItemId, float impactDistance = 0f, bool onTile = false, bool mends = false)
    {
        this.AimDirection = aim;
        this.Facing = aim;
        _strikeAim = aim;
        _itemId = heldItemId;
        _impactDistance = impactDistance;
        _onTile = onTile;
        _mends = mends;
        _running.Start(kind);
        if (HeroAttackTiming.IsSwing(kind, _running.ComboStep))
        {
            this.SwingTimer = _running.DurationSeconds;
        }
    }

    /// <summary>Runs the swing and hit flashes down by one frame.</summary>
    public void TickTimers(float fdt)
    {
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

    /// <summary>Takes one frame of the running action.</summary>
    /// <param name="fdt">The frame's seconds.</param>
    /// <param name="walking">Whether the player is drawn walking.</param>
    public void TickAction(float fdt, bool walking) => _running.Advance(fdt, walking);

    /// <summary>Breaks off the running action and the swing, as for one who falls.</summary>
    public void DropAct()
    {
        this.SwingTimer = 0f;
        _running.Stop();
    }

    /// <summary>Drops the flashes and the action, as on entering a world.</summary>
    public void Reset()
    {
        this.HitFlashTimer = 0f;
        this.VignetteTimer = 0f;
        _running.Stop();
    }

    /// <summary>Lets go of the flashes, the action and the combo, which were the last hero's.</summary>
    public void Forget()
    {
        this.Reset();
        this.ResetCombo();
    }

    /// <summary>Starts a new combo chain.</summary>
    public void ResetCombo() => _running.ForgetCombo();
}
