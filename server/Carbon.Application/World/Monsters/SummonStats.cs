// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Arenas;
using Carbon.Creatures;
using Carbon.Creatures.Components;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Maps.Streaming;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Monsters;

/// <summary>How strong a summoned monster is.</summary>
internal sealed class SummonStats(WorldSimulation simulation, CreatureSystems creatures, ChunkWorld2D chunkWorld, bool isArenaWorld)
{
    /// <summary>
    /// In an arena a summon is one more monster of the wave: its caller's level, on the arena's curves. Elsewhere it is
    /// scaled by where it is born, like any other.
    /// </summary>
    public ScaledMonsterStats Of(Entity caller, MonsterDefinition definition, Vector2 center) =>
        isArenaWorld && simulation.Entities.TryGetComponent(caller, out MonsterComponent monster)
            ? ArenaGrounds.StatsAt(definition, creatures.Spawner.Scaling.Config.StatCurves, monster.Level)
            : creatures.Spawner.Scaling.Compute(
                Vector2.Distance(center, chunkWorld.SpawnWorldPosition), creatures.Spawner.IsNight, definition);
}
