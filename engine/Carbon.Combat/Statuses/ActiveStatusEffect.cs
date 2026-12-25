// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Combat.Statuses;

/// <summary>
/// A running effect of a <see cref="StatusEffectBuffer"/>: what it does, with its identity, its origin, its time and its
/// stacks. A struct without references.
/// </summary>
/// <param name="EffectId">Status effect definition identifier.</param>
/// <param name="Stacking">How a repeated application is merged.</param>
/// <param name="MaxStacks">Maximum stack count permitted.</param>
/// <param name="Values">What the effect does.</param>
/// <param name="Origin">Who applied it.</param>
/// <param name="Time">Its time.</param>
/// <param name="Stacks">Current stack count.</param>
public readonly record struct ActiveStatusEffect(
    uint EffectId,
    StatusStacking Stacking,
    byte MaxStacks,
    StatusEffectValues Values,
    StatusOrigin Origin,
    StatusTimer Time,
    byte Stacks = 1)
{
    /// <summary>
    /// Gets the one number shown to the owner: the magnitude of all stacks, else the first multiplier that is not 1.
    /// </summary>
    public float ShownMagnitude
    {
        get
        {
            StatusModifiers modifiers = this.Values.Modifiers;
            return this.Values.Pulse.MagnitudePerStack > 0f ? this.Values.Pulse.MagnitudePerStack * this.Stacks
                : modifiers.MoveSpeed != 1f ? modifiers.MoveSpeed
                : modifiers.DamageDealt != 1f ? modifiers.DamageDealt
                : modifiers.ViewRadius != 1f ? modifiers.ViewRadius
                : modifiers.HealthRegen != 1f ? modifiers.HealthRegen
                : modifiers.StaminaRegen;
        }
    }
}
