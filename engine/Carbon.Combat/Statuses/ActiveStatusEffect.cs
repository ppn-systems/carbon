// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Combat.Statuses;

/// <summary>
/// A running effect of a <see cref="StatusEffectBuffer"/>: what it does, with its identity, its origin, its time and its
/// stacks. A struct without references; the set writes the time in place.
/// </summary>
/// <param name="EffectId">Status effect definition identifier.</param>
/// <param name="Stacking">How a repeated application is merged.</param>
/// <param name="MaxStacks">Maximum stack count permitted.</param>
/// <param name="Values">What the effect does.</param>
/// <param name="Origin">Who applied it.</param>
/// <param name="Time">Its time.</param>
/// <param name="Stacks">Current stack count.</param>
public record struct ActiveStatusEffect(
    uint EffectId,
    StatusStacking Stacking,
    byte MaxStacks,
    StatusEffectValues Values,
    StatusOrigin Origin,
    StatusTimer Time,
    byte Stacks = 1)
{
    /// <summary>
    /// Gets the one number shown to the owner: the headline of <see cref="StatusHeadlineRule"/>, the magnitude of all stacks
    /// together, 1 for an effect without one.
    /// </summary>
    public readonly float ShownMagnitude
    {
        get
        {
            StatusModifiers modifiers = this.Values.Modifiers;
            return StatusHeadlineRule.Of(this.Values.Pulse.MagnitudePerStack, in modifiers) switch
            {
                StatusHeadline.Magnitude => this.Values.Pulse.MagnitudePerStack * this.Stacks,
                StatusHeadline.MoveSpeed => modifiers.MoveSpeed,
                StatusHeadline.DamageDealt => modifiers.DamageDealt,
                StatusHeadline.ViewRadius => modifiers.ViewRadius,
                StatusHeadline.HealthRegen => modifiers.HealthRegen,
                StatusHeadline.StaminaRegen => modifiers.StaminaRegen,
                StatusHeadline.None => 1f,
                _ => 1f,
            };
        }
    }
}
