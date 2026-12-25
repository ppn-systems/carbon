// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.AI.Systems;
using Carbon.Combat.Attacks;
using Carbon.Combat.Statuses;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Entities;
using Carbon.Creatures.Components;
using Carbon.Creatures.Definitions;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;

namespace Carbon.Creatures.Systems;

/// <summary>
/// The body of a creature: crowd control holds it, a wind-up keeps it where it is, its statuses and a boss's enrage set
/// its pace, and some take on a status when they flee.
/// </summary>
public sealed class CreatureAiBody : IAiBody
{
    private readonly MonsterCatalog _catalog;
    private readonly Func<StatusEffectCatalog>? _statusCatalogProvider;
    private StatusEffectCatalog? _shippedStatuses;

    /// <param name="catalog">Monster catalog.</param>
    /// <param name="statusCatalogProvider">The status catalog the host runs with; without it the shipped one is read.</param>
    public CreatureAiBody(MonsterCatalog catalog, Func<StatusEffectCatalog>? statusCatalogProvider = null)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        _catalog = catalog;
        _statusCatalogProvider = statusCatalogProvider;
    }

    /// <inheritdoc/>
    public bool IsHeld(EntityRegistry entities, Entity actor)
    {
        ArgumentNullException.ThrowIfNull(entities);
        return entities.GetAttachmentStore<StatusEffectBuffer>().TryGet(actor, out StatusEffectBuffer? statuses) &&
            (statuses.ActiveControlMask & (CrowdControlMask.Stunned | CrowdControlMask.Rooted)) != 0;
    }

    /// <inheritdoc/>
    public bool IsWindingUp(EntityRegistry entities, Entity actor)
    {
        ArgumentNullException.ThrowIfNull(entities);
        return entities.TryGetComponent(actor, out AttackStateComponent attack) && attack.Phase == AttackPhase.Windup;
    }

    // The AI's own movement: status speed, and a boss's enrage. The monster brain composes both itself while it fights.
    /// <inheritdoc/>
    public float MoveSpeedScale(EntityRegistry entities, Entity actor)
    {
        ArgumentNullException.ThrowIfNull(entities);
        float scale = entities.GetAttachmentStore<StatusEffectBuffer>().TryGet(actor, out StatusEffectBuffer? statuses)
            ? statuses.MoveSpeedScale
            : 1f;
        if (!entities.TryGetComponent(actor, out MonsterComponent monster) || !entities.HasHealth(actor))
        {
            return scale;
        }

        MonsterDefinition definition = _catalog.GetDefinition(monster.MonsterIndex);
        HealthComponent health = entities.GetHealth(actor);
        return MonsterBrainSystem.IsEnraged(definition, health.Max > 0f ? health.Current / health.Max : 1f)
            ? scale * definition.Enrage.SpeedMultiplier
            : scale;
    }

    /// <inheritdoc/>
    public void StartFleeing(WorldSimulation world, Entity actor)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (!world.Entities.TryGetComponent(actor, out MonsterComponent monster))
        {
            return;
        }

        MonsterDefinition definition = _catalog.GetDefinition(monster.MonsterIndex);
        if (definition.Behavior.FleeStatusEffectKey is not { Length: > 0 } key)
        {
            return;
        }

        StatusEffectCatalog statuses = _statusCatalogProvider is not null
            ? _statusCatalogProvider()
            : (_shippedStatuses ??= StatusEffectCatalog.LoadShippedDefaults());
        if (!statuses.TryGetByKey(key, out StatusEffectDefinition effect))
        {
            return;
        }

        StatusEffectBuffer buffer = world.Entities.GetAttachmentStore<StatusEffectBuffer>()
            .GetOrAdd(actor, static () => new StatusEffectBuffer());
        ActorVisualEffectMask before = buffer.ActiveVisualMask;
        ushort tickRate = (ushort)Math.Clamp(world.Clock.TickRate, 1, ushort.MaxValue);
        ActiveStatusEffect active = StatusEffectCatalog.CreateActive(
            effect,
            tickRate,
            actor,
            StatusSource.Monster,
            definition.ArchetypeId,
            level: definition.Behavior.FleeStatusEffectLevel);
        _ = buffer.ApplyOrRefresh(in active);
        if (buffer.ActiveVisualMask != before)
        {
            world.MarkDirty(actor, EntityDirtyMask.Custom);
        }
    }
}
