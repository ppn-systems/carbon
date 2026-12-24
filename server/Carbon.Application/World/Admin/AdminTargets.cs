// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Admin;

/// <summary>The target rule of admin commands: a player who is connected and placed in the world.</summary>
internal sealed class AdminTargets : IAdminTargets
{
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;

    public AdminTargets(
        PlayerRegistry players,
        WorldSimulation simulation)
    {
        _players = players;
        _simulation = simulation;
    }

    public PlayerState? ResolveTargetPlayerLocked(ulong targetConnId, ulong actorConnId)
    {
        ulong id = targetConnId != 0UL ? targetConnId : actorConnId;
        if (id != 0UL && _players.TryGetByConnection(id, out PlayerState? state) && _simulation.Entities.HasTransform(state.Entity))
        {
            return state;
        }

        return null;
    }
}
