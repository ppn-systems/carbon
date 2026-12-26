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
/// The changes of the tick: one row for each body that changed, built once and shared by all observers. Called only under
/// the world lock; reuses its cache, so the steady state does not allocate.
/// </summary>
internal sealed class TickChanges(WorldSimulation simulation, EntityPicture picture)
{
    private readonly Dictionary<Entity, EntityDeltaEntry> _rows = new(64);

    /// <summary>Gets the row of a body that changed in this tick; <see langword="false"/> for one that did not.</summary>
    public bool TryGetRow(Entity entity, ulong networkId, out EntityDeltaEntry row)
    {
        if (_rows.TryGetValue(entity, out row))
        {
            return true;
        }

        if (simulation.GetDirtyFlags(entity) == EntityDirtyMask.None)
        {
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
        _rows[entity] = row;
        return true;
    }

    /// <summary>Clears the dirty flags of every active entity once all observers were replicated.</summary>
    public void ClearDirtyFlags()
    {
        _rows.Clear();
        simulation.ClearAllDirtyFlags();
    }
}
