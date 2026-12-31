// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Death;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Contracts.Entities.Death;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Admin.Acts;

/// <summary>How an operator's kill takes one monster and one player. Call under the world lock.</summary>
internal sealed class AdminSlayer(
    WorldSimulation simulation,
    Dictionary<ulong, NpcActorProfile> actors,
    CombatAnnouncer announcer,
    PlayerDeath death)
{
    /// <summary>Removes the monster of <paramref name="netId"/> and forgets its actor.</summary>
    /// <returns>Whether there was a living monster to take.</returns>
    public bool TrySlayMonsterLocked(ulong netId)
    {
        bool slain = false;
        if (simulation.TryGetEntityByNetworkId(netId, out Entity monster) && simulation.Entities.IsAlive(monster))
        {
            Vector2 pos = simulation.Entities.HasTransform(monster) ? simulation.Entities.GetTransform(monster).Position : Vector2.Zero;
            announcer.QueueCombatHit(pos, 0UL, netId, 999999f, 0f, false, true);
            simulation.DespawnEntity(monster);
            slain = true;
        }

        _ = actors.Remove(netId);
        return slain;
    }

    /// <summary>
    /// Kills a player whom god mode would otherwise keep. A duel is called off first and a war fighter only falls: the
    /// death itself decides that.
    /// </summary>
    public void SlayPlayerLocked(PlayerState victim)
    {
        victim.IsGodMode = false;
        Vector2 deathPos = simulation.Entities.GetTransform(victim.Entity).Position;
        death.KillPlayerLocked(victim, 0UL, deathPos, DeathCause.Unknown);
    }
}
