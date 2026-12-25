// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.AI.Threat;

/// <summary>
/// An actor calls for help. A pack (a non-zero <see cref="AiTacticsComponent.PackId"/>) calls its own within
/// <see cref="AiTacticsComponent.AssistRadius"/>; an actor without one is heard by every actor near it. Whoever hears
/// answers alike, and calls never cascade, so one pull cannot chain-aggro a region. Zero-allocation once threat tables
/// exist.
/// </summary>
public static class HelpCall
{
    /// <summary>How far the cry of an actor without a pack is heard.</summary>
    public const float LonerRadius = 160f;

    /// <summary>Gets whether <paramref name="entity"/> belongs to a pack that it can call.</summary>
    public static bool HasPack(EntityRegistry entities, Entity entity)
    {
        ArgumentNullException.ThrowIfNull(entities);
        return entities.TryGetComponent(entity, out AiTacticsComponent tactics) && tactics.PackId != 0 && tactics.AssistRadius > 0f;
    }

    /// <summary>Calls the pack of <paramref name="caller"/> against <paramref name="target"/>. Without a pack nobody hears it.</summary>
    /// <param name="world">World simulation.</param>
    /// <param name="caller">Actor calling for help.</param>
    /// <param name="callerPos">Caller position.</param>
    /// <param name="target">Hostile entity the pack should attack.</param>
    /// <param name="threat">Threat added to each ally's table (at least 1).</param>
    /// <param name="radiusMultiplier">Multiplier on the caller's assist radius (e.g. night aggression).</param>
    /// <param name="scratch">Caller-owned scratch buffer for the overlap query.</param>
    /// <returns>The number of allies who answered.</returns>
    public static int ToPack(
        WorldSimulation world,
        Entity caller,
        Vector2 callerPos,
        Entity target,
        float threat,
        float radiusMultiplier,
        Span<Entity> scratch)
    {
        ArgumentNullException.ThrowIfNull(world);

        EntityRegistry entities = world.Entities;
        if (!target.IsValid || !HasPack(entities, caller))
        {
            return 0;
        }

        AiTacticsComponent own = entities.GetComponent<AiTacticsComponent>(caller);
        float radius = own.AssistRadius * MathF.Max(0f, radiusMultiplier);
        uint layer = entities.HasCollider(caller) ? entities.GetCollider(caller).Layer : uint.MaxValue;
        world.Overlaps.Circle(callerPos, radius, scratch, out int count, layer == 0 ? uint.MaxValue : layer);

        float added = MathF.Max(1f, threat);
        int answered = 0;
        for (int i = 0; i < count; i++)
        {
            Entity ally = scratch[i];
            if (ally != caller &&
                ally != target &&
                entities.TryGetComponent(ally, out AiTacticsComponent tactics) &&
                tactics.PackId == own.PackId &&
                TryAnswer(entities, ally, target, added))
            {
                answered++;
            }
        }

        return answered;
    }

    /// <summary>Calls every actor of <paramref name="layerMask"/> within <see cref="LonerRadius"/>, as an actor without a pack does.</summary>
    /// <returns>The number of actors who answered.</returns>
    public static int ToAnyoneNear(
        WorldSimulation world,
        Entity caller,
        Vector2 callerPos,
        Entity target,
        float threat,
        uint layerMask,
        Span<Entity> scratch)
    {
        ArgumentNullException.ThrowIfNull(world);

        EntityRegistry entities = world.Entities;
        if (!target.IsValid)
        {
            return 0;
        }

        world.Overlaps.Circle(callerPos, LonerRadius, scratch, out int count, layerMask);
        int answered = 0;
        for (int i = 0; i < count; i++)
        {
            Entity ally = scratch[i];
            if (ally != caller && ally != target && TryAnswer(entities, ally, target, threat))
            {
                answered++;
            }
        }

        return answered;
    }

    // The dead, the fleeing and those on their way home are left alone. Who stood about goes after the enemy.
    private static bool TryAnswer(EntityRegistry entities, Entity ally, Entity target, float threat)
    {
        if (!entities.IsAlive(ally) ||
            !entities.HasComponent<AiBrainComponent>(ally) ||
            (entities.HasHealth(ally) && entities.GetHealth(ally).IsDead))
        {
            return false;
        }

        ref AiBrainComponent brain = ref entities.GetComponent<AiBrainComponent>(ally);
        if (brain.State is AiState.Flee or AiState.ReturnHome)
        {
            return false;
        }

        entities.GetAttachmentStore<ThreatTable>().GetOrAdd(ally, static () => new ThreatTable()).AddThreat(target, threat);
        if (brain.State is AiState.Idle or AiState.Patrol || (brain.State == AiState.Arriving && !brain.TargetEntity.IsValid))
        {
            brain = brain.Chasing(target);
        }

        return true;
    }
}
