// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Abstractions.World.Snapshots.Entities;
using Carbon.Application.World.Core.Spatial;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.Replication.Messages.Scene;
using Carbon.Combat.Statuses;
using Carbon.Contracts.Entities.Presence;
using Carbon.Simulation.ECS;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Replication.Visibility;

/// <summary>
/// Area-of-interest replication (audit SOLID-1, extracted from <see cref="AuthoritativeWorld"/>). Per observer and tick
/// it computes what entered, stayed and left the view, and stages the spawns, despawns and dirty-entity delta batch in
/// the outbound buffer. What a body looks like is <see cref="EntityPicture"/>'s, what changed in the tick
/// <see cref="TickChanges"/>'s. Reuses its scratch lists, so the steady state does not allocate. Called only under the
/// world lock.
/// </summary>
internal sealed class AoiReplicator : IWorldViews
{
    private readonly WorldSimulation _simulation;
    private readonly OutboundTickBuffer _outbound;
    private readonly SpatialAoiTracker _tracker;
    private readonly EntityPicture _picture;
    private readonly TickChanges _changes;
    private readonly ShotSides _sides;
    private readonly List<ulong> _refreshScratch = new(64);
    private readonly VisibilityChanges _view = new();

    /// <summary>Initializes a new instance of the <see cref="AoiReplicator"/> class.</summary>
    public AoiReplicator(
        WorldSimulation simulation,
        OutboundTickBuffer outbound,
        SpatialAoiTracker tracker,
        EntityPicture picture,
        TickChanges changes,
        ShotSides sides)
    {
        _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
        _outbound = outbound ?? throw new ArgumentNullException(nameof(outbound));
        _tracker = tracker ?? throw new ArgumentNullException(nameof(tracker));
        _picture = picture ?? throw new ArgumentNullException(nameof(picture));
        _changes = changes ?? throw new ArgumentNullException(nameof(changes));
        _sides = sides ?? throw new ArgumentNullException(nameof(sides));
    }

    /// <summary>
    /// Raised under the world lock for each entity whose spawn was staged because it entered an observer's view: the
    /// observer's connection, then the entity's network id. What is raised is staged after that spawn (ADR-153 D5).
    /// </summary>
    public event Action<ulong, ulong>? Entered;

    /// <summary>Gets the view radius in world units.</summary>
    public float ViewRadius => _tracker.ViewRadius;

    /// <summary>Begins to tell all observers anew. Call before the first <see cref="ReplicateTo"/> of a tick.</summary>
    public void StartRound() => _tracker.StartRound();

    /// <summary>Starts (or resets) visibility tracking for a connection; everything in view spawns again.</summary>
    public void Track(ulong connectionId) => _tracker.TrackConnection(connectionId);

    /// <summary>Stops visibility tracking for a connection.</summary>
    public void Untrack(ulong connectionId) => _tracker.UntrackConnection(connectionId);

    /// <summary>
    /// Stages this tick's spawns, despawns and delta batch for one observer. The delta batch is sent when any visible
    /// entity or the observer itself is to be told of. Returns the observer's own dirty flags.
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
        _tracker.ComputeVisibility(connectionId, selfNetworkId, selfPosition, _simulation, _view, viewScale);
        OutboundBatch pending = _outbound.Pending;

        for (int i = 0; i < _view.Entered.Count; i++)
        {
            if (_picture.TryBuildSpawnSnapshot(_view.Entered[i], out EntitySpawnSnapshot snap))
            {
                this.StageSpawn(connectionId, in snap);
                if (_simulation.TryGetEntityByNetworkId(snap.NetworkId, out Entity arrived))
                {
                    _changes.NoteArrival(connectionId, arrived);
                }

                this.Entered?.Invoke(connectionId, _view.Entered[i]);
            }
        }

        for (int i = 0; i < _view.Exited.Count; i++)
        {
            pending.Despawns.Add(new OutboundDespawn(connectionId, _view.Exited[i]));
        }

        int deltaOffset = pending.DeltaEntries.Count;
        for (int i = 0; i < _view.Visible.Count; i++)
        {
            VisibleBody body = _view.Visible[i];
            if (_simulation.Entities.IsAlive(body.Entity) &&
                (_changes.TryGetRow(body.Entity, body.NetworkId, out EntityDeltaEntry row) ||
                    _changes.TryGetArrivalRow(connectionId, body.Entity, body.NetworkId, out row)))
            {
                pending.DeltaEntries.Add(row);
            }
        }

        int deltaCount = pending.DeltaEntries.Count - deltaOffset;
        EntityDirtyMask selfDirty = _simulation.GetDirtyFlags(self);
        // The observer has no row: its change is noted here, and its place is said again like any row.
        _changes.Note(self);
        if (_changes.HasNews(self) || deltaCount > 0)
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

    /// <summary>
    /// Stages a new spawn of an entity whose looks changed, for the observers that already know it: their client
    /// replaces what it holds. Others get the new state with their first spawn. Call under the world lock.
    /// </summary>
    public void QueueSpawnRefresh(ulong networkId)
    {
        if (!_picture.TryBuildSpawnSnapshot(networkId, out EntitySpawnSnapshot updatedSnap))
        {
            return;
        }

        _tracker.CollectKnowers(networkId, _refreshScratch);
        for (int i = 0; i < _refreshScratch.Count; i++)
        {
            this.StageSpawn(_refreshScratch[i], in updatedSnap);
        }
    }

    // One picture serves every observer; only the side of a shot is each observer's own.
    private void StageSpawn(ulong connectionId, in EntitySpawnSnapshot snapshot) =>
        _outbound.Pending.Spawns.Add(new OutboundSpawn(
            connectionId,
            snapshot.Kind == EntityKind.Projectile
                ? snapshot with { IsHostile = _sides.IsHostile(connectionId, snapshot.NetworkId) }
                : snapshot));
}
