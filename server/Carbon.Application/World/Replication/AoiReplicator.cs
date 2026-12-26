// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.AI.Components;
using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Combat.Statuses;
using Carbon.Contracts.Entities;
using Carbon.Creatures.Components;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;
using Carbon.Application.World.Replication.Messages;
using Carbon.Abstractions.World.Snapshots;

namespace Carbon.Application.World.Replication;

/// <summary>
/// Area-of-interest replication (audit SOLID-1, extracted from <see cref="AuthoritativeWorld"/>). Per observer and tick
/// it computes what entered, stayed and left the view, and stages the spawns, despawns and dirty-entity delta batch in
/// the outbound buffer; at the end of the tick it clears every entity's dirty flags. Reuses its scratch lists, so the
/// steady state does not allocate. Called only under the world lock.
/// </summary>
internal sealed class AoiReplicator
{
    private readonly WorldSimulation _simulation;
    private readonly OutboundTickBuffer _outbound;
    private readonly List<ulong> _refreshScratch = new(64);
    private readonly SpawnIdentityResolver _identities;
    private readonly float _defaultRadius;
    private readonly SpatialAoiTracker _tracker;
    private readonly List<ulong> _entered = new(64);
    private readonly List<ulong> _visible = new(128);
    private readonly List<ulong> _exited = new(64);
    private readonly Dictionary<Entity, EntityDeltaEntry> _dirtyDeltaCache = new(64);

    /// <summary>Initializes a new instance of the <see cref="AoiReplicator"/> class.</summary>
    public AoiReplicator(
        WorldSimulation simulation,
        OutboundTickBuffer outbound,
        SpatialAoiTracker tracker,
        float defaultRadius,
        SpawnIdentityResolver identities)
    {
        _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
        _outbound = outbound ?? throw new ArgumentNullException(nameof(outbound));
        _identities = identities ?? throw new ArgumentNullException(nameof(identities));
        _defaultRadius = defaultRadius;
        _tracker = tracker ?? throw new ArgumentNullException(nameof(tracker));
    }

    /// <summary>
    /// Raised under the world lock for each entity whose spawn was staged because it entered an observer's view: the
    /// observer's connection, then the entity's network id. What is raised is staged after that spawn (ADR-153 D5).
    /// </summary>
    public event Action<ulong, ulong>? Entered;

    /// <summary>Gets the view radius in world units.</summary>
    public float ViewRadius => _tracker.ViewRadius;

    /// <summary>Starts (or resets) visibility tracking for a connection; everything in view spawns again.</summary>
    public void Track(ulong connectionId) => _tracker.TrackConnection(connectionId);

    /// <summary>Stops visibility tracking for a connection.</summary>
    public void Untrack(ulong connectionId) => _tracker.UntrackConnection(connectionId);

    /// <summary>
    /// Stages this tick's spawns, despawns and delta batch for one observer. The delta batch is sent when any visible
    /// entity or the observer itself changed. Returns the observer's own dirty flags.
    /// </summary>
    public EntityDirtyMask ReplicateTo(
        ulong connectionId,
        ulong selfNetworkId,
        Entity self,
        Vector2 selfPosition,
        uint lastClientTick,
        ulong serverTick)
    {
        // ADR-036 D9: blindness shrinks this observer's view, so distant entities leave the client.
        float viewScale = _simulation.Entities.GetAttachmentStore<StatusEffectBuffer>().TryGet(self, out StatusEffectBuffer? statuses) && statuses is not null
            ? statuses.ViewRadiusMultiplier
            : 1f;
        _tracker.ComputeVisibility(connectionId, selfNetworkId, selfPosition, _simulation, _entered, _visible, _exited, viewScale);
        OutboundBatch pending = _outbound.Pending;

        for (int i = 0; i < _entered.Count; i++)
        {
            if (this.TryBuildSpawnSnapshot(_entered[i], out EntitySpawnSnapshot snap))
            {
                pending.Spawns.Add(new OutboundSpawn(connectionId, snap));
                this.Entered?.Invoke(connectionId, _entered[i]);
            }
        }

        for (int i = 0; i < _exited.Count; i++)
        {
            pending.Despawns.Add(new OutboundDespawn(connectionId, _exited[i]));
        }

        int deltaOffset = pending.DeltaEntries.Count;
        for (int i = 0; i < _visible.Count; i++)
        {
            ulong visibleNetId = _visible[i];
            if (_simulation.TryGetEntityByNetworkId(visibleNetId, out Entity visibleEntity))
            {
                if (_dirtyDeltaCache.TryGetValue(visibleEntity, out EntityDeltaEntry cachedDelta))
                {
                    pending.DeltaEntries.Add(cachedDelta);
                }
                else if (_simulation.GetDirtyFlags(visibleEntity) != EntityDirtyMask.None)
                {
                    Vector2 pos = _simulation.Entities.GetTransform(visibleEntity).Position;
                    Vector2 vel = _simulation.Entities.HasVelocity(visibleEntity)
                        ? _simulation.Entities.GetVelocity(visibleEntity).Linear
                        : Vector2.Zero;
                    float hp = _simulation.Entities.HasHealth(visibleEntity)
                        ? _simulation.Entities.GetHealth(visibleEntity).Current
                        : 100f;
                    float jumpHeight = _simulation.Entities.TryGetComponent(visibleEntity, out JumpComponent jump)
                        ? jump.VisualHeight
                        : 0f;
                    ushort visualEffects = this.ComputeVisualEffects(visibleEntity);
                    EntityDeltaEntry entry = new(visibleNetId, pos.X, pos.Y, vel.X, vel.Y, hp, jumpHeight, visualEffects);
                    _dirtyDeltaCache[visibleEntity] = entry;
                    pending.DeltaEntries.Add(entry);
                }
            }
        }

        int deltaCount = pending.DeltaEntries.Count - deltaOffset;
        EntityDirtyMask selfDirty = _simulation.GetDirtyFlags(self);
        if (selfDirty != EntityDirtyMask.None || deltaCount > 0)
        {
            pending.Deltas.Add(new OutboundDelta(
                connectionId,
                serverTick,
                lastClientTick,
                selfPosition.X,
                selfPosition.Y,
                deltaOffset,
                deltaCount));
        }

        return selfDirty;
    }

    /// <summary>Clears the dirty flags of every active entity once all observers were replicated.</summary>
    public void ClearDirtyFlags()
    {
        _dirtyDeltaCache.Clear();
        _simulation.ClearAllDirtyFlags();
    }

    /// <summary>
    /// Stages a new spawn of an entity whose looks changed, for the observers that already know it: their client
    /// replaces what it holds. Others get the new state with their first spawn. Call under the world lock.
    /// </summary>
    public void QueueSpawnRefresh(ulong networkId)
    {
        if (!this.TryBuildSpawnSnapshot(networkId, out EntitySpawnSnapshot updatedSnap))
        {
            return;
        }

        _tracker.CollectKnowers(networkId, _refreshScratch);
        for (int i = 0; i < _refreshScratch.Count; i++)
        {
            _outbound.Pending.Spawns.Add(new OutboundSpawn(_refreshScratch[i], updatedSnap));
        }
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
            (byte)id.MonsterRank,
            id.WeaponEnchantLines,
            id.ArmorFx,
            this.ComputeVisualEffects(entity),
            id.Power);
        return true;
    }

    private ushort ComputeVisualEffects(Entity entity)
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

        return (ushort)mask;
    }
}
