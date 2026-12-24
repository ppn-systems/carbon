// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Rendering.Feedback;

/// <summary>
/// Displayed (eased) vitals meter fills and their ghost trails. Owned by <see cref="CombatFeedbackTracker"/>, which steps it
/// once per frame. Fills ease toward the true value; ghosts follow the displayed fill, so a drop leaves a trail and a rise does not.
/// </summary>
internal sealed class VitalsDisplayState
{
    /// <summary>A loss of health smaller than this share is no hit.</summary>
    private const float HitShare = 0.004f;

    private const float NoHit = 1000f;

    private bool _initialised;
    private float _lastHp;
    private float _lastPoints;

    /// <summary>Gets the displayed HP fill ratio.</summary>
    internal float Hp { get; private set; }

    /// <summary>Gets the HP ghost trail ratio (lags the HP fill on decrease).</summary>
    internal float HpGhost { get; private set; }

    /// <summary>Gets the seconds since health was last lost; large when it never was.</summary>
    internal float HitAge { get; private set; } = NoHit;

    /// <summary>Gets the displayed MP fill ratio.</summary>
    internal float Mp { get; private set; }

    /// <summary>Gets the MP ghost trail ratio.</summary>
    internal float MpGhost { get; private set; }

    /// <summary>Gets the displayed stamina fill ratio.</summary>
    internal float Stamina { get; private set; }

    /// <summary>Gets the stamina ghost trail ratio.</summary>
    internal float StaminaGhost { get; private set; }

    /// <summary>Gets the displayed hunger fill ratio.</summary>
    internal float Food { get; private set; }

    /// <summary>Gets the displayed rest fill ratio.</summary>
    internal float Rest { get; private set; }

    /// <summary>Snaps every displayed value and ghost to <paramref name="target"/> (no sweep from an old value).</summary>
    internal void Reset(in VitalsRatios target)
    {
        this.Hp = target.Hp;
        this.HpGhost = target.Hp;
        this.Mp = target.Mp;
        this.MpGhost = target.Mp;
        this.Stamina = target.Stamina;
        this.StaminaGhost = target.Stamina;
        this.Food = target.Food;
        this.Rest = target.Rest;
        this.HitAge = NoHit;
        this._lastHp = target.Hp;
        this._lastPoints = target.HpPoints;
        this._initialised = true;
    }

    /// <summary>Advances the eased fills and ghost trails one frame toward <paramref name="target"/>; the first call snaps to it.</summary>
    internal void Step(in VitalsRatios target, float frameDt)
    {
        if (!this._initialised)
        {
            this.Reset(target);
            return;
        }

        // A hit drops the fill at once, so the lost part stands clear; it drains after its bright moment.
        // Points and share must both fall: a higher maximum only shrinks the share, a lower one only takes points.
        bool hit = target.Hp < this._lastHp - HitShare && target.HpPoints < this._lastPoints;
        this._lastHp = target.Hp;
        this._lastPoints = target.HpPoints;
        this.HitAge = hit ? 0f : this.HitAge + frameDt;
        this.Hp = hit ? target.Hp : MeterSmoothing.Approach(this.Hp, target.Hp, frameDt);
        this.HpGhost = this.HitAge < MeterSmoothing.HitFlashSeconds
            ? MathF.Max(this.HpGhost, this.Hp)
            : MeterSmoothing.StepGhostRatio(this.HpGhost, this.Hp, frameDt);
        this.Mp = MeterSmoothing.Approach(this.Mp, target.Mp, frameDt);
        this.MpGhost = MeterSmoothing.StepGhostRatio(this.MpGhost, this.Mp, frameDt);
        this.Stamina = MeterSmoothing.Approach(this.Stamina, target.Stamina, frameDt);
        this.StaminaGhost = MeterSmoothing.StepGhostRatio(this.StaminaGhost, this.Stamina, frameDt);
        this.Food = MeterSmoothing.Approach(this.Food, target.Food, frameDt);
        this.Rest = MeterSmoothing.Approach(this.Rest, target.Rest, frameDt);
    }
}
