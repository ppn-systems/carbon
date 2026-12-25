// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.Creatures.Components;
using Carbon.Creatures.Definitions;
using Carbon.Physics.Obstacles;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Creatures.Fighting;

/// <summary>Reads a <see cref="Fighter"/> off the world: where it and its target stand, and how fast and hard it is.</summary>
internal sealed class FighterReader
{
    private readonly MonsterCatalog _catalog;

    public FighterReader(MonsterCatalog catalog) => _catalog = catalog;

    public Fighter Read(
        WorldSimulation world,
        Entity entity,
        in MonsterComponent monster,
        in AiBrainComponent brain,
        in FighterCondition condition,
        ulong tickIndex)
    {
        EntityRegistry entities = world.Entities;
        IWorldPhysics2D? physics = world.WorldPhysics;
        MonsterDefinition definition = _catalog.GetDefinition(monster.MonsterIndex);
        Vector2 position = entities.GetTransform(entity).Position;
        Vector2 targetPosition = entities.GetTransform(brain.TargetEntity).Position;
        Vector2 toTarget = targetPosition - position;
        float distance = toTarget.Length();

        uint terrainMask = entities.HasCollider(entity) ? entities.GetCollider(entity).Mask : uint.MaxValue;
        bool enraged = definition.IsEnragedAt(condition.HealthFraction);
        float speedScale = (physics is not null ? physics.GetMoveSpeedMultiplier(position, terrainMask) : 1f) *
            condition.SpeedScale * (enraged ? definition.Enrage.SpeedMultiplier : 1f);
        float damageScale = (enraged ? definition.Enrage.DamageMultiplier : 1f) * condition.DamageScale;

        return new Fighter
        {
            Entity = entity,
            Monster = monster,
            Definition = definition,
            Target = brain.TargetEntity,
            TargetLayerMask = brain.TargetLayerMask,
            Position = position,
            TargetPosition = targetPosition,
            Distance = distance,
            Direction = distance > 1e-3f ? toTarget / distance : Vector2.Zero,
            Speed = brain.MoveSpeed * speedScale,
            DamageScale = damageScale,
            HealthFraction = condition.HealthFraction,
            Side = StrafeSign(entity, tickIndex, definition.Behavior.StrafeSwitchTicks),
            TerrainMask = terrainMask,
            Physics = physics,
        };
    }

    private static float StrafeSign(Entity entity, ulong tick, uint switchTicks) =>
        (((tick / Math.Max(1U, switchTicks)) + (uint)entity.Id) & 1UL) == 0UL ? 1f : -1f;
}
