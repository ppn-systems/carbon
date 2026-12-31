// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Commands;
using Carbon.Application.World.Death;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Economy;

namespace Carbon.Application.World.Hosting.Composition;

/// <summary>Answers the gates of the command executor from the world's players.</summary>
internal sealed class PlayerCommandGates(SurvivalRequests survival, BagLocks bags, PlayerRegistry players) : ICommandGates
{
    public bool IsPlayerDead(ulong connectionId) => survival.IsPlayerDead(connectionId);

    public bool IsBagFrozen(ulong connectionId) => bags.IsBagFrozen(connectionId);

    public bool IsBagLocked(ulong connectionId) => bags.IsBagLocked(connectionId);

    public bool IsDueling(ulong connectionId) => players.TryGetByConnection(connectionId, out PlayerState? state) && state.Bout is not null;
}
