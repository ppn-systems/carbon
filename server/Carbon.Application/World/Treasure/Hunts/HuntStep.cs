// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Activities;
using Carbon.Economy.Treasure;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Treasure.Hunts;

/// <summary>The tick of the running hunts, one hunt after the other: its fight, or else its dig.</summary>
internal sealed class HuntStep(
    PlayerRegistry players, WorldSimulation simulation, WorldTables tables, RunningHunts hunts, TreasureDig dig, GuardWatch watch)
{
    private readonly List<Guid> _won = new(4);

    /// <summary>Runs once per tick under the world lock; allocates nothing while nothing happens.</summary>
    public void StepLocked()
    {
        if (hunts.Count == 0 || tables.Treasure is not { } table)
        {
            return;
        }

        _won.Clear();
        foreach (KeyValuePair<Guid, TreasureHunt> pair in hunts)
        {
            if (!this.StepHuntLocked(table, pair.Key, pair.Value))
            {
                _won.Add(pair.Key);
            }
        }

        for (int i = 0; i < _won.Count; i++)
        {
            hunts.RemoveLocked(_won[i]);
        }
    }

    private bool StepHuntLocked(TreasureTable table, Guid characterId, TreasureHunt hunt)
    {
        PlayerState? state = players.FindByCharacter(characterId);
        if (state is null || !simulation.Entities.HasTransform(state.Entity) || !simulation.Entities.HasHealth(state.Entity))
        {
            return true;
        }

        if (hunt.IsGuarded)
        {
            return watch.StepLocked(table, state, hunt);
        }

        dig.StepLocked(table, state, hunt);
        return true;
    }
}
