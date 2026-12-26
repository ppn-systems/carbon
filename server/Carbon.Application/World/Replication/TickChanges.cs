// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Replication;

/// <summary>
/// What is to be said of bodies in a tick: one row for each, built once and shared by all observers. A body is told in the
/// tick it changed and, so that a lost batch does not keep the old word standing, again <see cref="FirstRepeat"/> and
/// <see cref="LastRepeat"/> ticks after its last change (ADR-169). A repetition is no change: it sets no dirty flag.
/// Called only under the world lock; reuses its storage, so the steady state does not allocate.
/// </summary>
internal sealed class TickChanges(WorldSimulation simulation, EntityPicture picture)
{
    /// <summary>Ticks after its last change at which a body is told a second time.</summary>
    private const uint FirstRepeat = 3;

    /// <summary>Ticks after its last change at which a body is told for the last time.</summary>
    private const uint LastRepeat = 15;

    // The rows of this tick, each with whether its body had changed when it was built.
    private readonly Dictionary<Entity, (EntityDeltaEntry Row, bool Changed)> _rows = new(64);

    // The tick of the last change of each body still owed a repetition.
    private readonly Dictionary<Entity, uint> _changedAt = new(64);
    private uint _tick;

    /// <summary>
    /// Gets whether something is to be said of <paramref name="entity"/> in this tick. Ask for the observer's own body,
    /// which has no row: asking takes note of its change.
    /// </summary>
    public bool Tells(Entity entity)
    {
        if (simulation.GetDirtyFlags(entity) != EntityDirtyMask.None)
        {
            _changedAt[entity] = _tick;
            return true;
        }

        return _changedAt.TryGetValue(entity, out uint at) && _tick - at is FirstRepeat or LastRepeat;
    }

    /// <summary>Gets the row of a body to be told of in this tick, as it is now; <see langword="false"/> for any other.</summary>
    public bool TryGetRow(Entity entity, ulong networkId, out EntityDeltaEntry row)
    {
        // A row built to repeat a body is the old word once the body changes: it is built again for who asks next.
        if (_rows.TryGetValue(entity, out (EntityDeltaEntry Row, bool Changed) built) &&
            (built.Changed || simulation.GetDirtyFlags(entity) == EntityDirtyMask.None))
        {
            row = built.Row;
            return true;
        }

        if (!this.Tells(entity))
        {
            row = default;
            return false;
        }

        Vector2 pos = simulation.Entities.GetTransform(entity).Position;
        Vector2 vel = simulation.Entities.HasVelocity(entity)
            ? simulation.Entities.GetVelocity(entity).Linear
            : Vector2.Zero;
        float hp = simulation.Entities.HasHealth(entity)
            ? simulation.Entities.GetHealth(entity).Current
            : 100f;
        float jumpHeight = simulation.Entities.TryGetComponent(entity, out JumpComponent jump)
            ? jump.VisualHeight
            : 0f;
        row = new EntityDeltaEntry(networkId, pos.X, pos.Y, vel.X, vel.Y, hp, jumpHeight, picture.VisualEffectsOf(entity));
        _rows[entity] = (row, simulation.GetDirtyFlags(entity) != EntityDirtyMask.None);
        return true;
    }

    /// <summary>Ends the tick once all observers were replicated: clears the dirty flags and the rows.</summary>
    public void ClearDirtyFlags()
    {
        foreach ((Entity entity, uint at) in _changedAt)
        {
            if (_tick - at >= LastRepeat)
            {
                _ = _changedAt.Remove(entity);
            }
        }

        _tick++;
        _rows.Clear();
        simulation.ClearAllDirtyFlags();
    }
}
