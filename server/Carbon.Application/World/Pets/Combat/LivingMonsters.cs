// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Creatures.Components;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Pets.Combat;

/// <summary>Which entities are monsters that still live, so a pet may mind them. Call under the world lock.</summary>
internal sealed class LivingMonsters
{
    private readonly WorldSimulation _simulation;

    public LivingMonsters(WorldSimulation simulation) => _simulation = simulation;

    public bool Includes(Entity entity) =>
        entity.IsValid && _simulation.Entities.IsAlive(entity) && _simulation.Entities.HasTransform(entity) &&
        _simulation.Entities.HasComponent<MonsterComponent>(entity) && _simulation.Entities.HasHealth(entity) &&
        !_simulation.Entities.GetHealth(entity).IsDead;
}
