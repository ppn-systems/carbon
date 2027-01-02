// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading;
using Carbon.Application.World.Arenas;
using Carbon.Application.World.Core;
using Carbon.Application.World.Core.Time;
using Carbon.Application.World.Players;
using Carbon.Contracts.Adventures.Towers;

namespace Carbon.Application.World.Tower;

/// <summary>The way into a run and out of it, as the Keeper and the journeys ask for it. Takes the tower world's lock.</summary>
internal sealed class TowerAdmission(
    Lock gate,
    TowerRuns runs,
    TowerRunEnds ends,
    PlayerRegistry players,
    ArenaWayHome wayHome,
    WorldTables tables,
    WorldTicks ticks)
{
    /// <summary>Gets whether the character has a run here, connected or not.</summary>
    public bool HasTowerRun(Guid characterId)
    {
        lock (gate)
        {
            return runs.Find(characterId) is not null;
        }
    }

    /// <summary>Takes a free arena for a climber who has not arrived yet.</summary>
    public TowerError TryReserveTowerArena(Guid characterId, int floor, out Vector2 entry)
    {
        entry = default;
        lock (gate)
        {
            if (runs.Find(characterId) is not null)
            {
                return TowerError.InvalidRequest;
            }

            return runs.TryTake(characterId, floor, out entry) ? TowerError.None : TowerError.Full;
        }
    }

    /// <summary>Starts the run once the climber is in the arena; the next tick spawns the first floor.</summary>
    public bool StartTowerRun(Guid characterId, ulong connectionId)
    {
        lock (gate)
        {
            TowerRun? run = runs.Find(characterId);
            if (run is null || tables.Tower is null || !players.TryGetByConnection(connectionId, out _))
            {
                if (run is not null)
                {
                    ends.Release(run);
                }

                return false;
            }

            wayHome.Forget(connectionId);
            run.ConnectionId = connectionId;

            // A rest that is already over: the tick spawns the chosen floor.
            run.Floor--;
            run.Phase = TowerPhase.Break;
            run.DeadlineTick = ticks.Now;
            return true;
        }
    }

    /// <summary>Frees the arena of a run without a result: a failed entry, or a climber moved out of the tower.</summary>
    public void ReleaseTowerRun(Guid characterId)
    {
        lock (gate)
        {
            if (runs.Find(characterId) is { } run)
            {
                ends.Release(run);
            }
        }
    }

    /// <summary>Gives up the player's run; the tower step ends it on the next tick.</summary>
    public bool TryLeaveTower(ulong connectionId)
    {
        lock (gate)
        {
            if (!players.TryGetByConnection(connectionId, out PlayerState? state) || runs.Find(state.SourceCharacter.Id) is not { } run)
            {
                return false;
            }

            if (run.PendingEnd == TowerEndReason.None)
            {
                run.PendingEnd = TowerEndReason.Left;
            }

            return true;
        }
    }

    /// <summary>
    /// Ends the rest of the player's run, so the next tick starts the floor (ADR-225 D6). Only for a climber who is there,
    /// and only between two floors: a second request finds the floor already begun, or the same rest already over.
    /// </summary>
    public TowerError TryStartNextFloor(ulong connectionId)
    {
        lock (gate)
        {
            if (!players.TryGetByConnection(connectionId, out PlayerState? state) || runs.Find(state.SourceCharacter.Id) is not { } run)
            {
                return TowerError.InvalidRequest;
            }

            if (run.Phase != TowerPhase.Break || run.PendingEnd != TowerEndReason.None || run.ConnectionId != connectionId)
            {
                return TowerError.NotResting;
            }

            run.DeadlineTick = ticks.Now;
            return TowerError.None;
        }
    }
}
