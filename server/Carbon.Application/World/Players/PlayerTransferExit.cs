// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World.Duels;
using Carbon.Application.World.FastTravel;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Players;

/// <summary>Takes a player out of this world into another one, with their record (ADR-050). Call under the world lock.</summary>
internal sealed class PlayerTransferExit(
    PlayerRegistry players,
    TravelRules travel,
    DuelService duels,
    WorldSimulation simulation,
    PlayerDepartureService departure,
    DepartureRecord record,
    ArenaAbandon arenas)
{
    /// <summary>Captures a fresh snapshot, removes the player and says where they stood.</summary>
    public bool TryLeaveLocked(
        ulong connectionId,
        out CharacterRecord? snapshot,
        out Vector2 position,
        bool cancelDuel,
        bool refuseDead)
    {
        snapshot = null;
        position = default;

        // A vault commit in flight (ADR-085) holds this world's record; the player moves on once it is known. So does a
        // world that still has to save them with their plots. Entering a world revives, so the dead leave only by
        // respawning (ADR-031): asked under the same lock as the removal, so a hit on the tick cannot land in between.
        if (!players.TryGetByConnection(connectionId, out PlayerState? state) ||
            travel.IsRecordHeld(state) ||
            (refuseDead && state.IsDead))
        {
            return false;
        }

        // An operator's move calls the duel off; leaving the world would lose it.
        if (cancelDuel)
        {
            duels.CancelLocked(state);
        }

        position = simulation.Entities.GetTransform(state.Entity).Position;
        Guid characterId = state.SourceCharacter.Id;
        if (!departure.RemoveLocked(connectionId))
        {
            return false;
        }

        arenas.LeaveRunLocked(connectionId, characterId);
        _ = record.TryGetPendingLocked(players.Everyone.Values, characterId, out snapshot);
        record.HandOnLocked(characterId, snapshot);
        return snapshot is not null;
    }
}
