// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Carbon.Abstractions.Configuration;
using Carbon.Combat.Statuses;
using Carbon.Combat.Statuses.Config;
using Carbon.Items.Catalog;
using Carbon.Runtime.Launch;
using Carbon.Simulation.Clock;

namespace Carbon.Runtime.Composition.Accounts;

/// <summary>
/// Refuses the Debug overrides that only the loaded gameplay content can judge: a status effect or an item it does not
/// have. Both would otherwise be skipped, and a capture would show the wrong thing.
/// </summary>
internal static class DebugContentCheck
{
    public static void Apply(WorldDebugOverrides overrides, StatusEffectCatalog statuses, ItemRules items)
    {
        if (overrides.StatusEffects is { Length: > 0 } text)
        {
            string[] named = text.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            int expected = named is ["v1", ..] ? named.Length - 1 : named.Length;
            int read = new StatusSaveCodec(() => statuses, FixedTickClock.WorldTickRate).Read(text, persistedOnly: false).Count;
            if (expected == 0 || read < expected)
            {
                throw RefusedSettingException.Of(
                    "CARBON_DEBUG_STATUS_EFFECTS", "'v1;key:ms:stacks:level;...' or 'key:ms:stacks;...' of known effects", text);
            }
        }

        foreach (DebugStarterItem item in overrides.StarterItems.Where(item => !items.Items.TryGet(item.ItemId, out _)))
        {
            throw RefusedSettingException.Of("CARBON_DEBUG_STARTER_ITEMS", "a list of items the game has", $"{item.ItemId}");
        }
    }
}
