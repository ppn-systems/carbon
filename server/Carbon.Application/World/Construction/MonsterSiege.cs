// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Hosting;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures.Components;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Construction;

/// <summary>Traps that hurt monsters and monsters that break structures (ADR-096).</summary>
internal sealed class MonsterSiege(
    WorldSimulation simulation,
    Dictionary<ulong, NpcActorProfile> actorsByNetworkId,
    IWorldClock clock,
    TrapField field,
    TrapBites traps,
    SiegeBreaking breaking,
    ushort tickRate)
{
    /// <summary>Hurts monsters on traps, and lets chasing monsters break what stands in their way.</summary>
    public void Step()
    {
        if (actorsByNetworkId.Count == 0)
        {
            return;
        }

        bool checkSiegeThisTick = (clock.CurrentTick % tickRate) == 0UL;
        bool hasTraps = field.HasTraps;
        if (!checkSiegeThisTick && !(hasTraps && this.IsAnyMonsterOnATrap()))
        {
            return;
        }

        foreach (KeyValuePair<ulong, NpcActorProfile> kvp in actorsByNetworkId)
        {
            NpcActorProfile monster = kvp.Value;
            if (monster.Kind != EntityKind.Monster ||
                !simulation.TryGetEntityByNetworkId(kvp.Key, out Entity entity) ||
                !simulation.Entities.IsAlive(entity) ||
                !simulation.Entities.HasTransform(entity))
            {
                continue;
            }

            Vector2 position = simulation.Entities.GetTransform(entity).Position;
            if (hasTraps && traps.Bite(kvp.Key, monster, entity, position))
            {
                continue;
            }

            if (checkSiegeThisTick)
            {
                breaking.Break(monster, entity, position);
            }
        }

        traps.BuryLocked();
    }

    // Read off the monsters side by side: going through the actors costs far more, and mostly nobody stands on a trap.
    private bool IsAnyMonsterOnATrap()
    {
        EntityRegistry entities = simulation.Entities;
        ReadOnlySpan<int> slots = entities.GetPool<MonsterComponent>().EntitySlots;
        for (int i = 0; i < slots.Length; i++)
        {
            Entity monster = entities.GetEntity(slots[i]);
            if (monster.IsValid && entities.HasTransform(monster) &&
                field.TryGetAt(entities.GetTransform(monster).Position, out _, out _, out _))
            {
                return true;
            }
        }

        return false;
    }
}
