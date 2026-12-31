// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Core;
using Carbon.Application.World.Core.Combat;
using Carbon.Application.World.Core.Time;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using Carbon.Primitives.Time;
using Carbon.Simulation.ECS;

namespace Carbon.Application.World.Actions;

/// <summary>The wait after a consumable, the one the client starts when it sends. Called only under the world lock.</summary>
internal sealed class ConsumableWait(AbilityCooldowns cooldowns, WorldTables tables, int tickRate)
{
    private readonly AbilityCooldowns _cooldowns = cooldowns ?? throw new ArgumentNullException(nameof(cooldowns));
    private readonly WorldTables _tables = tables ?? throw new ArgumentNullException(nameof(tables));

    /// <summary>Gets whether the next consumable may be used.</summary>
    public bool IsOver(Entity entity) => _cooldowns.IsReady(entity, AbilityIds.Consumable);

    /// <summary>Starts the wait <paramref name="item"/> leaves behind, if it leaves one.</summary>
    public void Start(Entity entity, ItemArchetype item)
    {
        if (_tables.ItemRules.ItemCatalog.TryGet(item.Id, out ItemCatalogEntry? entry))
        {
            float seconds = ConsumableCooldown.SecondsAfter(ConsumableRules.UseOf(item, entry));
            if (seconds > 0f)
            {
                _cooldowns.Start(entity, AbilityIds.Consumable, (uint)Math.Max(15, (int)SimulationTicks.Nearest(seconds, tickRate)));
            }
        }
    }
}
