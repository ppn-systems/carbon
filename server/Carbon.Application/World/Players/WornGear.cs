// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;
using Carbon.Application.World.Progression;
using Carbon.Application.World.Replication;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Players;

/// <summary>What follows a change of the items a player wears or holds. Call under the world lock.</summary>
internal sealed class WornGear(DerivedStats derived, WorldSimulation simulation, PlayerUpdateReplicator updates)
    : IWornGear
{
    /// <inheritdoc/>
    public void RecomputeStats(PlayerState state) => derived.Recompute(state);

    /// <summary>Chests, shops, letters, crafting and pickups move items without saying so: compare what is held and worn.</summary>
    public void SyncLocked(PlayerState state)
    {
        GearSignature gear = GearSignature.Of(state);
        if (gear != state.StatsGear)
        {
            derived.Recompute(state);
            state.IsStatsDirty = true;
        }

        if (gear != state.LookGear)
        {
            this.BroadcastEquipment(state);
        }
    }

    /// <summary>Broadcasts the player's visible armor and held weapon to nearby players (after an item broke, ADR-035).</summary>
    public void BroadcastEquipment(PlayerState state)
    {
        if (simulation.Entities.HasTransform(state.Entity))
        {
            updates.StageEquipment(state, simulation.Entities.GetTransform(state.Entity).Position);
        }
    }
}
