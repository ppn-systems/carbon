// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Hud.Inventory;

namespace Carbon.Desktop.Rendering.Feedback;

/// <summary>True ratios [0..1] of the five vitals meters (HP, MP, stamina, hunger, rest) for one frame.</summary>
internal readonly record struct VitalsRatios(float Hp, float Mp, float Stamina, float Food, float Rest)
{
    /// <summary>Reads the local player's true vitals ratios from <paramref name="world"/>.</summary>
    internal static VitalsRatios From(IWorldCombatView world) => new(
        Ratio(world.LocalPlayerHealth, world.LocalPlayerMaxHealth),
        Ratio(world.LocalPlayerMana, world.LocalPlayerMaxMana),
        Ratio(world.LocalPlayerStamina, world.LocalPlayerMaxStamina),
        Ratio(world.LocalPlayerFood, world.LocalPlayerMaxFood),
        Ratio(world.LocalPlayerRest, world.LocalPlayerMaxRest));

    private static float Ratio(float value, float max) => Math.Clamp(value / MathF.Max(1f, max), 0f, 1f);
}

/// <summary>
/// Displayed (eased) vitals meter fills and their ghost trails. Owned by <see cref="CombatFeedbackTracker"/>, which steps it
/// once per frame. Fills ease toward the true value; ghosts follow the displayed fill, so a drop leaves a trail and a rise does not.
/// </summary>
internal sealed class VitalsDisplayState
{
    private bool _initialised;

    /// <summary>Gets the displayed HP fill ratio.</summary>
    internal float Hp { get; private set; }

    /// <summary>Gets the HP ghost trail ratio (lags the HP fill on decrease).</summary>
    internal float HpGhost { get; private set; }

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

        this.Hp = MeterSmoothing.Approach(this.Hp, target.Hp, frameDt);
        this.HpGhost = MeterSmoothing.StepGhostRatio(this.HpGhost, this.Hp, frameDt);
        this.Mp = MeterSmoothing.Approach(this.Mp, target.Mp, frameDt);
        this.MpGhost = MeterSmoothing.StepGhostRatio(this.MpGhost, this.Mp, frameDt);
        this.Stamina = MeterSmoothing.Approach(this.Stamina, target.Stamina, frameDt);
        this.StaminaGhost = MeterSmoothing.StepGhostRatio(this.StaminaGhost, this.Stamina, frameDt);
        this.Food = MeterSmoothing.Approach(this.Food, target.Food, frameDt);
        this.Rest = MeterSmoothing.Approach(this.Rest, target.Rest, frameDt);
    }
}
