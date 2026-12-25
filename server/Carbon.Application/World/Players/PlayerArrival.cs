// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Abstractions.Persistence;
using Carbon.Simulation.ECS;

namespace Carbon.Application.World.Players;

/// <summary>Turns a saved record into a player standing in the world, not yet listed. Under the world lock.</summary>
internal sealed class PlayerArrival(DebugArrival debug, ArrivalSpot spot, PlayerBodySpawner bodies, PlayerEntryService entry)
{
    /// <summary>Spawns the body and loads the state onto it.</summary>
    public PlayerState ArriveLocked(
        ulong connectionId,
        ref CharacterRecord character,
        out Vector2 position,
        out bool diedBeforeLogout,
        out bool refunded)
    {
        // ADR-031: a character saved dead (it logged out before respawning) respawns at the sanctuary with full vitals.
        diedBeforeLogout = character.CurrentHealth <= 0f;
        position = spot.Choose(character, diedBeforeLogout);
        Entity entity = bodies.Spawn(connectionId, position, out ulong networkId);
        return entry.Admit(
            connectionId,
            networkId,
            entity,
            ref character,
            position,
            diedBeforeLogout,
            debug.StartLevel,
            debug.StatusEffects,
            out refunded,
            out _);
    }
}
