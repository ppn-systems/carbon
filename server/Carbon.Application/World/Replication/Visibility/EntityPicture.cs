// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.Abstractions.World.Snapshots.Entities;
using Carbon.Combat.Statuses;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures.Components;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Replication.Visibility;

/// <summary>
/// What a body looks like to whoever sees it: its spawn and the signs it shows. Called only under the world lock; a
/// picture allocates nothing.
/// </summary>
internal sealed class EntityPicture
{
    private readonly WorldSimulation _simulation;
    private readonly SpawnIdentityResolver _identities;
    private readonly float _defaultRadius;

    public EntityPicture(WorldSimulation simulation, float defaultRadius, SpawnIdentityResolver identities)
    {
        _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
        _identities = identities ?? throw new ArgumentNullException(nameof(identities));
        _defaultRadius = defaultRadius;
    }

    /// <summary>Builds the spawn snapshot of a replicated entity: its physical state plus its <see cref="SpawnIdentity"/>.</summary>
    public bool TryBuildSpawnSnapshot(ulong networkId, out EntitySpawnSnapshot snapshot)
    {
        if (!_simulation.TryGetEntityByNetworkId(networkId, out Entity entity) || !_simulation.Entities.HasTransform(entity))
        {
            snapshot = default;
            return false;
        }

        Vector2 pos = _simulation.Entities.GetTransform(entity).Position;
        Vector2 vel = _simulation.Entities.HasVelocity(entity)
            ? _simulation.Entities.GetVelocity(entity).Linear
            : Vector2.Zero;
        float radius = _simulation.Entities.HasCollider(entity)
            ? _simulation.Entities.GetCollider(entity).Radius
            : _defaultRadius;
        float hp = _simulation.Entities.HasHealth(entity)
            ? _simulation.Entities.GetHealth(entity).Current
            : 100f;
        float maxHp = _simulation.Entities.HasHealth(entity)
            ? _simulation.Entities.GetHealth(entity).Max
            : 100f;

        SpawnIdentity id = _identities(networkId);
        snapshot = new EntitySpawnSnapshot(
            networkId,
            id.Kind,
            id.Archetype,
            id.Name,
            pos.X,
            pos.Y,
            vel.X,
            vel.Y,
            radius,
            hp,
            maxHp,
            id.HeadId,
            id.ChestId,
            id.LegsId,
            id.FeetId,
            id.WeaponId,
            id.Level,
            id.LootCount,
            id.WeaponUpgrade,
            id.LootCurrency,
            id.LootOwnerNetworkId,
            id.LootProtectionMs,
            id.Look,
            id.MonsterRank,
            id.WeaponEnchantLines,
            id.ArmorFx,
            this.VisualEffectsOf(entity),
            id.Power);
        return true;
    }

    /// <summary>The signs a body shows, folded from its statuses, its traits and its arrival.</summary>
    public ushort VisualEffectsOf(Entity entity)
    {
        ActorVisualEffectMask mask = ActorVisualEffectMask.None;
        if (_simulation.Entities.GetAttachmentStore<StatusEffectBuffer>().TryGet(entity, out StatusEffectBuffer? statuses) && statuses is not null)
        {
            mask |= statuses.ActiveVisualMask;
        }

        if (_simulation.Entities.TryGetComponent(entity, out MonsterComponent monster) &&
            (monster.Traits & MonsterTraits.RareProc) != 0)
        {
            mask |= ActorVisualEffectMask.RareSlimedTrait;
        }

        if (_simulation.Entities.TryGetComponent(entity, out AiBrainComponent brain) && brain.State == AiState.Arriving)
        {
            mask |= ActorVisualEffectMask.Arriving;
        }

        // One that follows shows no name until it is struck (ADR-231 D8).
        if (brain.IsLyingHidden() || brain.State == AiState.Stalk)
        {
            mask |= ActorVisualEffectMask.Hidden;
        }

        if (_simulation.Entities.GetAttachmentStore<PreparingMark>().TryGet(entity, out PreparingMark? preparing) && preparing is { IsOn: true })
        {
            mask |= ActorVisualEffectMask.Preparing;
        }

        return (ushort)mask;
    }
}
