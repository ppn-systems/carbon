// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Activities;
using Carbon.Application.World.Treasure.Rewards;
using Carbon.Contracts.Adventures.Treasure;
using Carbon.Economy.Treasure;
using Carbon.Primitives.Time;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Treasure.Hunts;

/// <summary>Watches the fight over a treasure (ADR-088 D3): won, or the guards are sent off and the hunt stays.</summary>
internal sealed class GuardWatch(
    WorldSimulation simulation,
    TreasureGuards guards,
    TreasurePrize prize,
    TreasureStatuses statuses,
    HuntingGround ground,
    IWorldClock clock,
    ushort tickRate)
{
    /// <summary><see langword="false"/> when the hunt was won and leaves the running ones.</summary>
    public bool StepLocked(TreasureTable table, PlayerState state, TreasureHunt hunt)
    {
        bool lost = false;
        for (int i = hunt.Guards.Count - 1; i >= 0; i--)
        {
            Entity guard = hunt.Guards[i];
            bool alive = simulation.Entities.IsAlive(guard);
            if (alive && !(simulation.Entities.HasHealth(guard) && simulation.Entities.GetHealth(guard).IsDead))
            {
                continue;
            }

            // Removed by something else than a death: not a kill.
            lost |= !alive;
            guards.RemoveLocked(hunt, i);
        }

        if (!lost && hunt.IsWon)
        {
            return !prize.TryWinLocked(state, hunt);
        }

        Vector2 position = simulation.Entities.GetTransform(state.Entity).Position;
        float leash = table.Settings.GuardLeashTiles * ground.TileSize;
        bool away = Vector2.DistanceSquared(position, ground.CentreOf(hunt.Record.TileX, hunt.Record.TileY)) > leash * leash;
        hunt.AwaySinceTick = !away ? 0UL : hunt.AwaySinceTick == 0UL ? clock.CurrentTick : hunt.AwaySinceTick;

        // Death or too long away sends the guards off.
        if (lost || state.IsDead ||
            (away && clock.CurrentTick - hunt.AwaySinceTick >= SimulationTicks.CutOff(table.Settings.GuardAwaySeconds, tickRate)))
        {
            guards.DespawnLocked(hunt);
            statuses.QueueLocked(state.Session.ConnectionId, TreasureEvent.GuardsGone, hunt);
        }

        return true;
    }
}
