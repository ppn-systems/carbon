// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Arenas;
using Carbon.Application.World.Players;
using Carbon.Contracts.Entities.Presence;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Rift.Runs;

/// <summary>
/// Who is in the rift world this tick: players without a place are sent home, and the monsters of each zone are counted.
/// Call under the rift world's lock.
/// </summary>
internal sealed class RiftCensus(
    RiftRuns runs,
    PlayerRegistry players,
    Dictionary<ulong, NpcActorProfile> actorsByNetworkId,
    WorldSimulation simulation,
    ArenaWayHome wayHome,
    RiftBodies bodies,
    RiftModifierEffects effects)
{
    /// <summary>Counts again; the same pass tells the rules of each monster.</summary>
    /// <returns>Whether any zone is taken.</returns>
    public bool Take(bool second)
    {
        // Whoever stands here without a place (restart, admin move, ended run) goes back to Skyhaven.
        foreach (KeyValuePair<ulong, PlayerState> kvp in players)
        {
            if (runs.FindMember(kvp.Value.SourceCharacter.Id, out _) is null && wayHome.SendOut(kvp.Key))
            {
                bodies.Restore(kvp.Value);
            }
        }

        if (runs.Count == 0)
        {
            return false;
        }

        for (int i = 0; i < runs.Count; i++)
        {
            runs.At(i).MonstersLeft = 0;
        }

        foreach (KeyValuePair<ulong, NpcActorProfile> kvp in actorsByNetworkId)
        {
            if (kvp.Value.Kind == EntityKind.Monster &&
                simulation.TryGetEntityByNetworkId(kvp.Key, out Entity monster) &&
                simulation.Entities.HasTransform(monster) &&
                runs.TryGetRoomAt(simulation.Entities.GetTransform(monster).Position, out int at, out _) &&
                runs[at] is { } owner)
            {
                owner.MonstersLeft++;
                effects.MonsterStands(owner, monster, kvp.Value.Rank, second);
            }
        }

        return true;
    }
}
