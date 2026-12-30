// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Combat.Attacks;
using Carbon.Combat.Components;
using Carbon.Combat.Statuses;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures.Components;
using Carbon.Creatures.Definitions;
using Carbon.Simulation.Clock;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Systems;
using Carbon.Simulation.World;

namespace Carbon.Creatures.Systems;

/// <summary>
/// Holds the velocity of a pushed monster for <see cref="KnockbackComponent.DurationTicks"/> ticks. The AI, brain and
/// attack systems all set velocity every tick, so this runs after them in <see cref="SimulationPhase.PreUpdate"/> and
/// before movement, which keeps a pushed monster out of walls and, for a water creature, inside its water. Elites take
/// half the push; bosses, rooted monsters and a monster winding up or making a leap take none. Zero-allocation per tick.
/// </summary>
public sealed class KnockbackSystem : ISimulationSystem
{
    private const float EliteScale = 0.5f;

    private readonly MonsterCatalog _catalog;

    /// <summary>Initializes a new instance of the <see cref="KnockbackSystem"/> class.</summary>
    /// <param name="catalog">Monster catalog, which says which monsters are bosses.</param>
    public KnockbackSystem(MonsterCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        _catalog = catalog;
    }

    /// <inheritdoc/>
    public SimulationPhase Phase => SimulationPhase.PreUpdate;

    /// <inheritdoc/>
    public void Update(WorldSimulation world, FixedTickArgs tick)
    {
        ArgumentNullException.ThrowIfNull(world);

        EntityRegistry entities = world.Entities;
        ComponentPool<KnockbackComponent> pool = entities.GetPool<KnockbackComponent>();

        // Backwards: a removal moves the last entry into the freed place.
        for (int i = pool.EntitySlots.Length - 1; i >= 0; i--)
        {
            Entity entity = entities.GetEntity(pool.EntitySlots[i]);
            if (!entity.IsValid)
            {
                continue;
            }

            KnockbackComponent knockback = entities.GetComponent<KnockbackComponent>(entity);
            float scale = this.ScaleOf(entities, entity);
            Vector2 push = knockback.Velocity * scale;
            if (knockback.TicksRemaining == 0 || scale <= 0f || IsRooted(entities, entity) || IsLeaping(entities, entity))
            {
                // Whatever steers the monster has already set this tick's velocity; only a push nobody replaced is left.
                if (entities.HasVelocity(entity) && entities.GetVelocity(entity).Linear == push)
                {
                    world.SetLinearVelocity(entity, Vector2.Zero);
                }

                _ = entities.RemoveComponent<KnockbackComponent>(entity);
                continue;
            }

            world.SetLinearVelocity(entity, push);
            entities.SetComponent(entity, knockback with { TicksRemaining = (ushort)(knockback.TicksRemaining - 1) });
        }
    }

    private float ScaleOf(EntityRegistry entities, Entity entity)
    {
        if (!entities.TryGetComponent(entity, out MonsterComponent monster))
        {
            return 1f;
        }

        if (monster.Rank == MonsterRank.Boss || _catalog.GetDefinition(monster.MonsterIndex).IsBoss)
        {
            return 0f;
        }

        return monster.IsElite ? EliteScale : 1f;
    }

    // A leap lands in the circle it announced, so a push that meets one is dropped.
    private static bool IsLeaping(EntityRegistry entities, Entity entity) =>
        entities.TryGetComponent(entity, out AttackStateComponent attack) &&
        attack.Kind == AttackKind.Leap &&
        attack.Phase is AttackPhase.Windup or AttackPhase.Travel;

    private static bool IsRooted(EntityRegistry entities, Entity entity) =>
        entities.GetAttachmentStore<StatusEffectBuffer>().TryGet(entity, out StatusEffectBuffer? statuses) &&
        statuses is not null &&
        (statuses.ActiveControlMask & CrowdControlMask.Rooted) != 0;
}
