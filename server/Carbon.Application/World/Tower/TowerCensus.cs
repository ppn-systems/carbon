// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Arenas;
using Carbon.Application.World.Players;
using Carbon.Contracts.Adventures.Towers;
using Carbon.Contracts.Entities.Presence;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Tower;

/// <summary>
/// Who is in the tower this tick: the climber of each started run and the monsters in its arena. Call under the tower
/// world's lock.
/// </summary>
internal sealed class TowerCensus(
    TowerRuns runs,
    PlayerRegistry players,
    Dictionary<ulong, NpcActorProfile> actorsByNetworkId,
    WorldSimulation simulation,
    ArenaWayHome wayHome)
{
    /// <summary>Counts again.</summary>
    /// <returns>Whether any run is started.</returns>
    public bool Take()
    {
        bool anyRun = false;
        for (int arena = 0; arena < runs.Count; arena++)
        {
            if (runs[arena] is { Phase: not TowerPhase.None } run)
            {
                anyRun = true;
                run.MonstersLeft = 0;
                run.ConnectionId = 0UL;
            }
        }

        // Whoever stands in the tower without a run (restart, admin move, ended run) goes back to Skyhaven.
        foreach (KeyValuePair<ulong, PlayerState> kvp in players)
        {
            if (runs.Find(kvp.Value.SourceCharacter.Id) is { } run)
            {
                run.ConnectionId = kvp.Key;
            }
            else
            {
                _ = wayHome.SendOut(kvp.Key);
            }
        }

        if (!anyRun)
        {
            return false;
        }

        foreach (KeyValuePair<ulong, NpcActorProfile> kvp in actorsByNetworkId)
        {
            if (kvp.Value.Kind == EntityKind.Monster &&
                simulation.TryGetEntityByNetworkId(kvp.Key, out Entity monster) &&
                simulation.Entities.HasTransform(monster) &&
                runs.TryGetArenaAt(simulation.Entities.GetTransform(monster).Position, out int at) &&
                runs[at] is { } owner)
            {
                owner.MonstersLeft++;
            }
        }

        return true;
    }
}
