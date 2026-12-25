// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Combat.Statuses.Config;

namespace Carbon.Combat.Statuses;

/// <summary>
/// Gives a set of effects one application: a derived effect is refused, a group replaces what is held, a percent pulse is
/// capped by the latest blow, and the set merges the rest (ADR-029, ADR-036 D3, ADR-102).
/// </summary>
public static class StatusApplicationRule
{
    /// <summary>Applies <paramref name="application"/> to <paramref name="effects"/>.</summary>
    /// <param name="effects">The body's effects.</param>
    /// <param name="application">What is applied.</param>
    /// <param name="catalog">The definitions in effect, which say the group of what is held.</param>
    /// <param name="tickRate">Simulation ticks per second.</param>
    /// <returns>Whether the application changed the set; a derived effect or a weaker one does not.</returns>
    public static bool Apply(StatusEffectBuffer effects, in StatusApplication application, StatusEffectCatalog catalog, ushort tickRate)
    {
        ArgumentNullException.ThrowIfNull(effects);
        ArgumentNullException.ThrowIfNull(application.Definition);
        ArgumentNullException.ThrowIfNull(catalog);
        if (application.Definition.Derived != StatusDerivation.None)
        {
            return false;
        }

        RemoveGroup(effects, application.Definition.Group, catalog);
        ActiveStatusEffect effect = application.ToEffect(tickRate, effects.LastBlow);
        return effects.ApplyOrRefresh(in effect);
    }

    // A new effect of a group replaces the one the body holds, whichever is stronger (a meal).
    private static void RemoveGroup(StatusEffectBuffer effects, string group, StatusEffectCatalog catalog)
    {
        if (group.Length == 0)
        {
            return;
        }

        for (int i = effects.Count - 1; i >= 0; i--)
        {
            uint id = effects.ActiveEffects[i].EffectId;
            if (catalog.TryGet(id, out StatusEffectDefinition held) && string.Equals(held.Group, group, StringComparison.Ordinal))
            {
                _ = effects.RemoveByEffectId(id);
            }
        }
    }
}
