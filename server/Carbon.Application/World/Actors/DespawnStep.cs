// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Application.World.Core.Spatial;
using Carbon.Application.World.Projectiles;
using Carbon.Simulation.Events;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Actors;

/// <summary>Forgets what was known about the entities the simulation took away this tick. Call under the world lock.</summary>
internal sealed class DespawnStep(
    WorldSimulation simulation,
    GroundLootBook groundLoot,
    Dictionary<ulong, NpcActorProfile> actorsByNetworkId,
    ProjectileService projectiles)
{
    /// <summary>Reads the despawns of the simulation and clears them.</summary>
    public void StepLocked()
    {
        ReadOnlySpan<EntityDespawnedEvent> despawns = simulation.Events.Read<EntityDespawnedEvent>();
        for (int i = 0; i < despawns.Length; i++)
        {
            ulong netId = despawns[i].NetworkId;
            if (netId != 0UL)
            {
                groundLoot.Forget(netId);
                _ = actorsByNetworkId.Remove(netId);
                projectiles.Forget(netId);
            }
        }

        simulation.Events.Clear<EntityDespawnedEvent>();
        groundLoot.ForgetDeadStacks();
    }
}
