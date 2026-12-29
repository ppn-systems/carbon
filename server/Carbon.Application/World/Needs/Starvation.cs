// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Bouts;
using Carbon.Application.World.Combat;
using Carbon.Application.World.Death;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Contracts.Entities.Death;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Needs;

/// <summary>What starving does to a player: the damage, and the end of it. Call under the world lock.</summary>
internal sealed class Starvation(
    WorldSimulation simulation,
    ICharacterChanges characters,
    PlayerDeath death,
    BoutDefeat defeat,
    CombatAnnouncer announcer)
{
    /// <summary>A pulse of starvation has taken health.</summary>
    public void HurtLocked(PlayerState state)
    {
        state.IsStatsDirty = true;
        characters.MarkDirty(state, inventoryChanged: false);
    }

    /// <summary>A pulse of starvation has taken the last of it: a fighter loses the bout, anyone else dies.</summary>
    public void EndLocked(PlayerState state)
    {
        // ADR-084 D4: in a duel nobody dies; the fighter loses it. A duel that just restored them leaves them alive.
        if (state.Bout is not null)
        {
            defeat.DefeatLocked(state, byEnemy: false);
            return;
        }

        if (simulation.Entities.GetHealth(state.Entity).Current > 0f)
        {
            return;
        }

        // Starvation (health is already 0) enters the same dead state as a monster kill (ADR-031).
        Vector2 deathPos = simulation.Entities.GetTransform(state.Entity).Position;
        death.KillPlayerLocked(state, 0UL, deathPos, DeathCause.Starvation);
        announcer.QueueCombatHit(deathPos, state.Session.PlayerNetworkId, state.Session.PlayerNetworkId, 0f, 0f, false, true);
    }
}
