// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Combat.Statuses.Config;

namespace Carbon.Combat.Statuses;

/// <summary>
/// The harvest yield a buffer's effects give (ADR-126 D11). It is read from the definitions in effect, not copied onto
/// the running effect.
/// </summary>
public static class StatusHarvestYield
{
    /// <summary>Gets the product of every active effect's harvest yield multiplier.</summary>
    public static float HarvestYieldMultiplier(this StatusEffectBuffer buffer, StatusEffectCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        ArgumentNullException.ThrowIfNull(catalog);

        StatusFold fold = StatusFold.Empty;
        ReadOnlySpan<ActiveStatusEffect> effects = buffer.ActiveEffects;
        for (int i = 0; i < effects.Length; i++)
        {
            if (catalog.TryGet(effects[i].EffectId, out StatusEffectDefinition definition))
            {
                fold.AddHarvestYield(definition.HarvestYieldMultiplier);
            }
        }

        return fold.HarvestYield;
    }
}
