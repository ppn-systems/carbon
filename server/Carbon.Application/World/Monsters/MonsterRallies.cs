// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Core;
using Carbon.Application.World.StatusEffects;
using Carbon.Creatures.Components;
using Carbon.Creatures.Definitions;
using Carbon.Progression.Actors;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Monsters;

/// <summary>What the cry of a leader does for those of its kind nearby: health and a status. Call under the world lock.</summary>
internal sealed class MonsterRallies(WorldSimulation simulation, MonsterCatalog catalog, StatusEffectService statusEffects)
{
    private readonly Entity[] _nearby = new Entity[32];

    public void Rally(Entity caller)
    {
        if (!simulation.Entities.TryGetComponent(caller, out MonsterComponent leader) ||
            !MonsterRallyPolicy.TryGetRally(catalog.GetDefinition(leader.MonsterIndex).ArchetypeId, out MonsterRallySpec rally))
        {
            return;
        }

        Vector2 center = simulation.Entities.GetTransform(caller).Position;
        simulation.Overlaps.Circle(center, rally.RadiusPx, _nearby, out int nearbyAllies, WorldLayers.Monster);
        bool hasStatus = statusEffects.Catalog.TryGetByKey(rally.StatusEffectKey, out Carbon.Combat.Statuses.Config.StatusEffectDefinition statusDef);
        for (int a = 0; a < nearbyAllies; a++)
        {
            Entity ally = _nearby[a];
            if (ally == caller ||
                !simulation.Entities.IsAlive(ally) ||
                !simulation.Entities.TryGetComponent(ally, out MonsterComponent allyComp) ||
                !rally.IncludesAlly(catalog.GetDefinition(allyComp.MonsterIndex).ArchetypeId))
            {
                continue;
            }

            if (rally.HealMaxHealthRatio > 0f && simulation.Entities.HasHealth(ally))
            {
                ref HealthComponent allyHp = ref simulation.Entities.GetHealth(ally);
                if (allyHp.Current > 0f && allyHp.Current < allyHp.Max)
                {
                    allyHp = allyHp with { Current = MathF.Min(allyHp.Max, allyHp.Current + (allyHp.Max * rally.HealMaxHealthRatio)) };
                    simulation.MarkDirty(ally, EntityDirtyMask.Health);
                }
            }

            if (hasStatus)
            {
                _ = statusEffects.Apply(ally, statusDef, caller, Carbon.Combat.Statuses.StatusSource.Monster, rally.CasterArchetypeId, level: rally.StatusLevel);
            }
        }
    }
}
