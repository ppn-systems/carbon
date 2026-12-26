// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Combat;
using Carbon.Application.World.Hosting;
using Carbon.Contracts.Entities;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Construction;

/// <summary>Traps that hurt monsters and monsters that break structures (ADR-096).</summary>
internal sealed class MonsterSiege(
    WorldSimulation simulation,
    Dictionary<ulong, NpcActorProfile> actorsByNetworkId,
    IWorldClock clock,
    TrapBites traps,
    SiegeBreaking breaking,
    MonsterDeathService deaths,
    ushort tickRate)
{
    private readonly List<ulong> _killedByTrap = new(4);

    /// <summary>Hurts monsters on traps, and lets chasing monsters break what stands in their way.</summary>
    public void Step()
    {
        if (actorsByNetworkId.Count == 0)
        {
            return;
        }

        bool checkSiegeThisTick = (clock.CurrentTick % tickRate) == 0UL;
        bool hasTraps = traps.HasTraps;
        if (!checkSiegeThisTick && !hasTraps)
        {
            return;
        }

        _killedByTrap.Clear();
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
                _killedByTrap.Add(kvp.Key);
                continue;
            }

            if (checkSiegeThisTick)
            {
                breaking.Break(monster, entity, position);
            }
        }

        // Not in the loop above: a death takes its actor out of the table.
        for (int i = 0; i < _killedByTrap.Count; i++)
        {
            if (simulation.TryGetEntityByNetworkId(_killedByTrap[i], out Entity dead))
            {
                deaths.Die(dead);
            }
        }
    }
}
