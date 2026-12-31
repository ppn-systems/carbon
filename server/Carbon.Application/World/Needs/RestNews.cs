// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Activities;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages.Player;
using Carbon.Contracts.Entities.Vitals;

namespace Carbon.Application.World.Needs;

/// <summary>
/// Who hears how a player rests (ADR-206 D4): once a tick, after everything that may end a rest, each player is compared
/// with what was last told, so no way of waking has to remember to say it. Called only under the world lock.
/// </summary>
internal sealed class RestNews(PlayerRegistry players, Onlookers onlookers, OutboundTickBuffer outbound)
{
    /// <summary>Tells the player and those who know them of every rest that changed.</summary>
    public void StepLocked()
    {
        foreach (KeyValuePair<ulong, PlayerState> pair in players.Everyone)
        {
            PlayerState state = pair.Value;
            ToldRest now = ToldRest.Of(state.RestMode, state.RestBedTileX, state.RestBedTileY);
            if (now == state.ToldRest)
            {
                continue;
            }

            state.ToldRest = now;
            if (onlookers.TryStageWithThemselvesLocked(state, out int offset, out int count))
            {
                this.Stage(offset, count, state.Session.PlayerNetworkId, in now);
            }
        }
    }

    /// <summary><paramref name="networkId"/> came into an observer's view; a resting player is told of to that one.</summary>
    public void ArrivedLocked(ulong observerConnectionId, ulong networkId)
    {
        if (!players.TryGetByNetworkId(networkId, out PlayerState? state) || state.RestMode == RestMode.None)
        {
            return;
        }

        (int offset, int count) = outbound.Pending.AddRecipient(observerConnectionId);
        ToldRest now = ToldRest.Of(state.RestMode, state.RestBedTileX, state.RestBedTileY);
        this.Stage(offset, count, networkId, in now);
    }

    private void Stage(int offset, int count, ulong networkId, in ToldRest rest) =>
        outbound.Pending.Rests.Add(new OutboundRest(offset, count, networkId, rest.Mode, rest.BedTileX, rest.BedTileY));
}
