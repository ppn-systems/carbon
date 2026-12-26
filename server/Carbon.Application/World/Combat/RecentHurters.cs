// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Players;
using Carbon.Combat;
using Carbon.Combat.Components;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Combat;

/// <summary>Who hurt a monster, kept on the monster, and who of them is credited with it (ADR-091). Call under the world lock.</summary>
internal sealed class RecentHurters(WorldSimulation simulation, PlayerRegistry players)
{
    /// <summary>Remembers that <paramref name="attacker"/> hurt the monster.</summary>
    public void Note(PlayerState attacker, ulong monsterNetworkId)
    {
        if (!simulation.TryGetEntityByNetworkId(monsterNetworkId, out Entity monster))
        {
            return;
        }

        _ = simulation.Entities.TryGetComponent(monster, out RecentHurtersComponent hurters);
        simulation.Entities.SetComponent(monster, RecentHurtersRule.Note(hurters, attacker.SourceCharacter.Id));
    }

    /// <summary>The last player who hurt the monster and is still in this world.</summary>
    public PlayerState? Credited(Entity monster)
    {
        if (!simulation.Entities.TryGetComponent(monster, out RecentHurtersComponent hurters))
        {
            return null;
        }

        for (int i = 0; i < RecentHurtersComponent.Capacity && hurters[i] != Guid.Empty; i++)
        {
            if (players.FindByCharacter(hurters[i]) is { } player)
            {
                return player;
            }
        }

        return null;
    }
}
