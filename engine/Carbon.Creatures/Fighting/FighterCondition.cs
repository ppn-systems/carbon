// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Combat.Components;
using Carbon.Combat.Statuses;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;

namespace Carbon.Creatures.Fighting;

/// <summary>What shape a monster is in this tick: its health, and what its statuses do to it.</summary>
/// <param name="IsDead">Whether it has health and none is left.</param>
/// <param name="HealthFraction">Share of its health left; 1 without health.</param>
/// <param name="IsStunned">Whether a stun holds it.</param>
/// <param name="SpeedScale">What its statuses do to its pace.</param>
/// <param name="DamageScale">What its statuses do to its blows.</param>
internal readonly record struct FighterCondition(bool IsDead, float HealthFraction, bool IsStunned, float SpeedScale, float DamageScale)
{
    public static FighterCondition Of(EntityRegistry entities, Entity monster)
    {
        bool hasHealth = entities.HasHealth(monster);
        HealthComponent health = hasHealth ? entities.GetHealth(monster) : default;
        float fraction = hasHealth && health.Max > 0f ? health.Current / health.Max : 1f;
        bool dead = hasHealth && health.IsDead;
        return entities.GetAttachmentStore<StatusEffectBuffer>().TryGet(monster, out StatusEffectBuffer? statuses)
            ? new FighterCondition(
                dead,
                fraction,
                (statuses.ActiveControlMask & CrowdControlMask.Stunned) != 0,
                statuses.MoveSpeedScale,
                statuses.DamageDealtMultiplier)
            : new FighterCondition(dead, fraction, IsStunned: false, SpeedScale: 1f, DamageScale: 1f);
    }
}
