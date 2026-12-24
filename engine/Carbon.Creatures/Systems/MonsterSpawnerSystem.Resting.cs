// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.Combat.Statuses;
using Carbon.Creatures.Definitions;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Creatures.Systems;

public sealed partial class MonsterSpawnerSystem
{
    // What a player covers in more than one scan at mount speed, so a monster wakes before it could matter.
    private const float WakeMargin = 192f;

    private float NoticeRange(MonsterDefinition def)
    {
        float night = MathF.Max(def.Behavior.NightAggroMultiplier, 1.25f) * _config.BloodMoon.AggroMultiplierBonus;
        return (def.AggroRange * night) + WakeMargin;
    }

    // Lets a monster that no player could see or be noticed by skip its thinking, moving and colliding (ADR-118 D10).
    // Waking goes by the position kept, which is exact for a monster at rest; going to rest reads the monster first.
    private void RestOrWake(WorldSimulation world, ref TrackedMonster tracked, bool near, bool fresh, ulong now)
    {
        if (near)
        {
            if (tracked.Resting)
            {
                _ = world.Entities.RemoveComponent<Dormant>(tracked.Entity);
                tracked.Resting = false;
            }
        }
        else if (fresh)
        {
            if (!tracked.Called && now >= tracked.HurtUntil && IsIdle(world.Entities, tracked.Entity))
            {
                Rest(world, ref tracked);
            }
            else if (tracked.Resting)
            {
                _ = world.Entities.RemoveComponent<Dormant>(tracked.Entity);
                tracked.Resting = false;
            }
        }
    }

    private static void Rest(WorldSimulation world, ref TrackedMonster tracked)
    {
        world.SetLinearVelocity(tracked.Entity, Vector2.Zero);
        world.Entities.SetComponent(tracked.Entity, default(Dormant));
        tracked.Resting = true;
    }

    // Not fighting, not on its way home and under no timed effect.
    private static bool IsIdle(EntityRegistry entities, Entity monster) =>
        (!entities.TryGetComponent(monster, out AiBrainComponent brain) ||
         (brain.State is AiState.Idle or AiState.Patrol && !brain.TargetEntity.IsValid && !brain.Marches)) &&
        (!entities.GetAttachmentStore<StatusEffectBuffer>().TryGet(monster, out StatusEffectBuffer? effects) ||
         effects is null || effects.Count == 0);
}
