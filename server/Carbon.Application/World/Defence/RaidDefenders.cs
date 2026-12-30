// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Grounds;
using Carbon.Application.World.Players;
using Carbon.Maps.Building.Defence;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Defence;

/// <summary>
/// Who holds a plot (ADR-096): a living player near the post whom the plot's owner lets build. Call under the world lock.
/// </summary>
internal sealed class RaidDefenders(
    PlayerRegistry players, WorldSimulation simulation, DefenceGrounds grounds, BuildPermissionTable permissions, DefenceRules rules,
    float tileSize)
{
    /// <summary>Gets whether the player holds the plot of the post.</summary>
    public bool IsNear(PlayerState player, ulong ownerId, int postX, int postY)
    {
        if (player.IsDead || !simulation.Entities.IsAlive(player.Entity) || !simulation.Entities.HasTransform(player.Entity) ||
            !permissions.CanModify(StructureOwners.OwnerIdOf(player.SourceCharacter.Id), ownerId))
        {
            return false;
        }

        Vector2 position = simulation.Entities.GetTransform(player.Entity).Position;
        return DefencePlots.IsPresent(
            rules, postX, postY, TileSpace.TileOf(position.X, tileSize), TileSpace.TileOf(position.Y, tileSize));
    }

    /// <summary>Gets the highest power among those who hold the plot of a post, and never less than the one given.</summary>
    public ulong StrongestPower(ulong ownerId, int postX, int postY, ulong atLeast)
    {
        ulong strongest = atLeast;
        foreach (KeyValuePair<ulong, PlayerState> entry in players)
        {
            if (this.IsNear(entry.Value, ownerId, postX, postY))
            {
                strongest = Math.Max(strongest, entry.Value.Power);
            }
        }

        return strongest;
    }

    /// <summary>Gets whether anybody in the world holds the plot.</summary>
    public bool Holds(DefenceBattle battle)
    {
        foreach (KeyValuePair<ulong, PlayerState> entry in players)
        {
            if (this.IsNear(entry.Value, battle.OwnerId, battle.PostX, battle.PostY))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Gets whether the player is holding a base against a running raid, and so stays there.</summary>
    public bool IsDefendingLocked(PlayerState state)
    {
        for (int i = 0; i < grounds.Battles.Count; i++)
        {
            DefenceBattle battle = grounds.Battles[i];
            if (this.IsNear(state, battle.OwnerId, battle.PostX, battle.PostY))
            {
                return true;
            }
        }

        return false;
    }
}
