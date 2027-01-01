// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Spatial;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Core.Spatial;

/// <summary>
/// Tracks Area of Interest (AoI) visibility sets per connected session and computes entered/exited/visible
/// entity slices using reusable scratch buffers so tick synchronization stays allocation-free and $O(1)$ per lookup.
/// An entity enters within <see cref="ViewRadius"/> but only leaves beyond that radius plus the exit margin, so one wandering
/// along the view edge does not despawn and respawn on the client every few ticks.
/// </summary>
public sealed class SpatialAoiTracker
{
    private const int InitialScratchCapacity = 256;
    private const int InitialSlots = 1024;

    /// <summary>
    /// Default hysteresis band, in world units, between the enter radius and the exit radius. It equals the two-tile
    /// slack the world adds to the view radius for nearby-connection broadcasts, so an entity in the band still gets
    /// its combat and attack-phase broadcasts.
    /// </summary>
    public const float DefaultExitMargin = 64f;

    private readonly Dictionary<ulong, HashSet<ulong>> _visibleByConnection = new();
    // Everyone seen in one evaluation; filled only when somebody left.
    private readonly HashSet<ulong> _currentIds = new(InitialScratchCapacity);
    private readonly float _viewRadius;
    private readonly float _exitRadius;
    private readonly HashSet<ulong> _unseen = new();
    private int[] _broadphaseBuffer = new int[InitialScratchCapacity];

    // Who stands in each entity slot and where, read once for all the observers of a round.
    private Body[] _bodies = new Body[InitialSlots];
    private ulong _round = 1UL;

    /// <summary>
    /// Initializes a new instance of the <see cref="SpatialAoiTracker"/> class.
    /// </summary>
    /// <param name="viewRadius">Visibility half-extent in world units: entities enter the view inside it.</param>
    /// <param name="exitMargin">Extra distance beyond <paramref name="viewRadius"/> before a visible entity leaves.</param>
    public SpatialAoiTracker(float viewRadius = 768f, float exitMargin = DefaultExitMargin)
    {
        _viewRadius = viewRadius > 0f ? viewRadius : 768f;
        _exitRadius = _viewRadius + MathF.Max(0f, exitMargin);
    }

    /// <summary>Gets the configured Area of Interest radius in world units (the enter radius).</summary>
    public float ViewRadius => _viewRadius;

    /// <summary>Begins to look for all observers anew: bodies may have moved, come or gone since the last round.</summary>
    public void StartRound() => _round++;

    /// <summary>Nothing sees <paramref name="networkId"/> from the next tick on, until it is revealed.</summary>
    /// <param name="networkId">What to hide.</param>
    public void Hide(ulong networkId) => _ = _unseen.Add(networkId);

    /// <summary>Lets <paramref name="networkId"/> be seen again.</summary>
    /// <param name="networkId">What was hidden.</param>
    public void Reveal(ulong networkId) => _ = _unseen.Remove(networkId);

    /// <summary>
    /// Registers or resets the visibility set for a session connection.
    /// </summary>
    /// <param name="connectionId">Connection identifier.</param>
    public void TrackConnection(ulong connectionId)
    {
        if (!_visibleByConnection.TryGetValue(connectionId, out HashSet<ulong>? set))
        {
            _visibleByConnection[connectionId] = new HashSet<ulong>(64);
        }
        else
        {
            set.Clear();
        }
    }

    /// <summary>
    /// Removes all AoI tracking state for a disconnected session.
    /// </summary>
    /// <param name="connectionId">Connection identifier.</param>
    public void UntrackConnection(ulong connectionId) =>
        _ = _visibleByConnection.Remove(connectionId);

    /// <summary>Fills <paramref name="output"/> with the connections that hold <paramref name="networkId"/> in their view.</summary>
    public void CollectKnowers(ulong networkId, List<ulong> output)
    {
        ArgumentNullException.ThrowIfNull(output);
        output.Clear();
        foreach (KeyValuePair<ulong, HashSet<ulong>> view in _visibleByConnection)
        {
            if (view.Value.Contains(networkId))
            {
                output.Add(view.Key);
            }
        }
    }

    /// <summary>
    /// Evaluates visible network entities around <paramref name="observerPosition"/>, filling
    /// <paramref name="changes"/> with newly entered network IDs, still-visible bodies, and departed network IDs. <paramref name="radiusScale"/>
    /// shrinks both the enter and the exit radius for this observer (blindness, ADR-036 D9). Within one round
    /// (<see cref="StartRound"/>) every body counts as standing where the first observer near it found it.
    /// </summary>
    public void ComputeVisibility(
        ulong connectionId,
        ulong selfNetworkId,
        Vector2 observerPosition,
        WorldSimulation simulation,
        VisibilityChanges changes,
        float radiusScale = 1f)
    {
        ArgumentNullException.ThrowIfNull(simulation);
        ArgumentNullException.ThrowIfNull(changes);
        List<ulong> enteredIds = changes.Entered;
        List<VisibleBody> visible = changes.Visible;
        List<ulong> exitedIds = changes.Exited;

        enteredIds.Clear();
        visible.Clear();
        exitedIds.Clear();

        if (!_visibleByConnection.TryGetValue(connectionId, out HashSet<ulong>? known))
        {
            known = new HashSet<ulong>(64);
            _visibleByConnection[connectionId] = known;
        }

        CellCoord centerCell = simulation.SpatialGrid.WorldToCell(observerPosition);
        int cellRadius = Math.Max(1, (int)MathF.Ceiling(_exitRadius / simulation.SpatialGrid.CellSize));
        simulation.SpatialGrid.QueryCellRadius(in centerCell, cellRadius, _broadphaseBuffer, out int hits);

        // A full buffer may have clipped the query: grow and re-query in this same tick, because any entity left out
        // would read as "exited" and be despawned on the client, then respawned on the next tick.
        while (hits >= _broadphaseBuffer.Length)
        {
            _broadphaseBuffer = new int[_broadphaseBuffer.Length * 2];
            simulation.SpatialGrid.QueryCellRadius(in centerCell, cellRadius, _broadphaseBuffer, out hits);
        }

        float scale = float.IsFinite(radiusScale) ? Math.Clamp(radiusScale, 0f, 1f) : 1f;
        float enterRadiusSq = _viewRadius * scale * _viewRadius * scale;
        float exitRadiusSq = _exitRadius * scale * _exitRadius * scale;
        ComponentPool<NetworkIdentity> identities = simulation.Entities.GetPool<NetworkIdentity>();
        ComponentPool<Transform2D> transforms = simulation.Entities.GetPool<Transform2D>();
        for (int i = 0; i < hits; i++)
        {
            int slot = _broadphaseBuffer[i];
            if (slot >= _bodies.Length)
            {
                Array.Resize(ref _bodies, Math.Max(slot + 1, _bodies.Length * 2));
            }

            ref Body body = ref _bodies[slot];
            if (body.Round != _round)
            {
                body = this.Look(simulation.Entities.GetEntity(slot), identities, transforms);
            }

            float distSq = Vector2.DistanceSquared(observerPosition, body.Position);
            if (distSq > exitRadiusSq || !body.Entity.IsValid || body.NetworkId == selfNetworkId)
            {
                continue;
            }

            if (known.Contains(body.NetworkId))
            {
                visible.Add(new VisibleBody(body.Entity, body.NetworkId));
            }
            else if (!(distSq > enterRadiusSq))
            {
                _ = known.Add(body.NetworkId);
                enteredIds.Add(body.NetworkId);
            }
        }

        // Everyone seen now is known by here, so equal counts prove that nobody left.
        if (known.Count != visible.Count + enteredIds.Count)
        {
            this.TakeOutThoseWhoLeft(known, enteredIds, visible, exitedIds);
        }
    }

    // Reads who stands in a slot; one that nobody can see is noted as no entity.
    private Body Look(Entity entity, ComponentPool<NetworkIdentity> identities, ComponentPool<Transform2D> transforms) =>
        entity.IsValid &&
        identities.TryGet(entity.Id, out NetworkIdentity identity) &&
        !_unseen.Contains(identity.NetworkId) &&
        transforms.TryGet(entity.Id, out Transform2D transform)
            ? new Body(_round, entity, identity.NetworkId, transform.Position)
            : new Body(_round, Entity.Null, 0UL, Vector2.Zero);

    // An entity slot as it was in a round.
    private readonly record struct Body(ulong Round, Entity Entity, ulong NetworkId, Vector2 Position);

    private void TakeOutThoseWhoLeft(HashSet<ulong> known, List<ulong> enteredIds, List<VisibleBody> visible, List<ulong> exitedIds)
    {
        _currentIds.Clear();
        for (int i = 0; i < enteredIds.Count; i++)
        {
            _ = _currentIds.Add(enteredIds[i]);
        }

        for (int i = 0; i < visible.Count; i++)
        {
            _ = _currentIds.Add(visible[i].NetworkId);
        }

        foreach (ulong oldId in known)
        {
            if (!_currentIds.Contains(oldId))
            {
                exitedIds.Add(oldId);
            }
        }

        for (int i = 0; i < exitedIds.Count; i++)
        {
            _ = known.Remove(exitedIds[i]);
        }
    }
}
