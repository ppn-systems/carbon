// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Activities;
using Carbon.Application.World.Players.Economy;
using Carbon.Contracts.Adventures.Treasure;
using Carbon.Contracts.Common;
using Carbon.Economy.Treasure;
using Carbon.Primitives.Time;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Treasure.Hunts;

/// <summary>A player digs (ADR-088 D2): what starts it, what breaks it, how long it takes and what it finds.</summary>
internal sealed class TreasureDig(
    WorldSimulation simulation,
    BagLocks bags,
    IWorldClock clock,
    GuardRaising raising,
    TreasureStatuses statuses,
    HuntingGround ground,
    ushort tickRate)
{
    public OpStatus TryStartLocked(TreasureTable table, PlayerState state, TreasureHunt hunt)
    {
        if (state.IsDead || !ground.HostsHunts)
        {
            return OpStatus.Forbidden;
        }

        ulong connectionId = state.Session.ConnectionId;
        if (hunt.DigEndTick != 0UL || hunt.IsGuarded || bags.IsBagLocked(connectionId))
        {
            return OpStatus.Conflict;
        }

        hunt.DigEndTick = clock.CurrentTick + (ulong)SimulationTicks.RoundedUp(table.Settings.DigSeconds, tickRate);
        hunt.Still = new StandingStill(simulation.Entities.GetTransform(state.Entity).Position, simulation.Entities.GetHealth(state.Entity).Current);
        statuses.QueueLocked(connectionId, TreasureEvent.Digging, hunt);
        return OpStatus.Ok;
    }

    /// <summary>Breaks or finishes the running dig of a hunt. Nothing without one.</summary>
    public void StepLocked(TreasureTable table, PlayerState state, TreasureHunt hunt)
    {
        if (hunt.DigEndTick == 0UL)
        {
            return;
        }

        ulong connectionId = state.Session.ConnectionId;
        Vector2 position = simulation.Entities.GetTransform(state.Entity).Position;
        float health = simulation.Entities.GetHealth(state.Entity).Current;
        if (state.IsDead || bags.IsBagLocked(connectionId) || hunt.Still.IsBroken(position, health))
        {
            hunt.DigEndTick = 0UL;
            statuses.QueueLocked(connectionId, TreasureEvent.DigCancelled, hunt);
            return;
        }

        hunt.Still.See(health);
        if (clock.CurrentTick < hunt.DigEndTick)
        {
            return;
        }

        hunt.DigEndTick = 0UL;
        float tiles = Vector2.Distance(position, ground.CentreOf(hunt.Record.TileX, hunt.Record.TileY)) / ground.TileSize;
        TreasureEvent answer = table.JudgeDig(tiles) switch
        {
            DigFinding.Found => raising.TryRaiseLocked(table, state, hunt) ? TreasureEvent.Guarded : TreasureEvent.DigCancelled,
            DigFinding.VeryNear => TreasureEvent.VeryNear,
            DigFinding.Near => TreasureEvent.Near,
            DigFinding.Far or _ => TreasureEvent.Far,
        };
        statuses.QueueLocked(connectionId, answer, hunt);
    }
}
