// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Combat.Statuses;
using Carbon.Simulation.ECS;
using Carbon.Survival.Config;

namespace Carbon.Application.World.StatusEffects;

/// <summary>The list of effects sent to the owner (ADR-029 D9): the timed ones, then the derived ones.</summary>
internal sealed class OwnerStatusList(StatusEffectService statusEffects, NeedsStatusEffects needsEffects, ushort tickRate)
{
    /// <summary>Appends the effects of <paramref name="entity"/> to <paramref name="output"/>.</summary>
    public void Collect(Entity entity, NeedsConfig needsConfig, List<StatusEffectEntry> output)
    {
        ArgumentNullException.ThrowIfNull(output);
        if (statusEffects.TryGetBuffer(entity, out StatusEffectBuffer buffer))
        {
            ReadOnlySpan<ActiveStatusEffect> active = buffer.ActiveEffects;
            for (int i = 0; i < active.Length; i++)
            {
                ActiveStatusEffect effect = active[i];
                output.Add(new StatusEffectEntry(
                    (ushort)effect.EffectId,
                    effect.Stacks,
                    effect.RemainingMs(tickRate),
                    effect.DurationMs(tickRate),
                    effect.ShownMagnitude,
                    (byte)effect.Source,
                    effect.SourceId,
                    effect.Level));
            }
        }

        needsEffects.Append(entity, needsConfig, output);
    }
}
