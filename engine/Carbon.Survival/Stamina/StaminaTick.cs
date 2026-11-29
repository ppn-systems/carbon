// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Survival.Stamina;

/// <summary>
/// Shared fixed-tick / frame stamina step (ADR-032, ADR-033, audit DUP-5): sprint drain takes priority over
/// swimming strokes, otherwise stamina regenerates after its delay scaled by movement, rest, needs, and status effects.
/// </summary>
public static class StaminaTick
{
    /// <summary>Advances <paramref name="meter"/> by one step according to <paramref name="input"/>.</summary>
    public static StaminaTickOutcome Step(ref StaminaMeter meter, StaminaConfig config, in StaminaTickInput input)
    {
        ArgumentNullException.ThrowIfNull(config);
        if (input.IsDead)
        {
            return default;
        }

        if (input.IsMoving && input.WantsSprint && meter.TryDrain(config.SprintDrainPerSecond * input.DeltaSeconds, config))
        {
            return new StaminaTickOutcome(IsSprinting: true, IsSwimStroking: false, IsDrained: true);
        }

        if (input.IsSwimming &&
            input.IsMoving &&
            config.SwimDrainPerSecond > 0f &&
            meter.TryDrain(config.SwimDrainPerSecond * input.DeltaSeconds, config))
        {
            return new StaminaTickOutcome(IsSprinting: false, IsSwimStroking: true, IsDrained: true);
        }

        StaminaRegenContext context = new(
            input.IsMoving,
            input.IsResting,
            input.Fatigue,
            input.Hunger,
            input.StatusRegenMultiplier);
        meter.Regenerate(input.DeltaSeconds, input.MaxStamina, config.GetRegenPerSecond(in context), config);
        return default;
    }
}
