// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Contracts.Maps.Days;

namespace Carbon.Application.World.Sleep;

/// <summary>Keeps where a player stands with the night, and tells them when that changes. Call under the world lock.</summary>
internal sealed class SleepNews(OutboundTickBuffer outbound)
{
    public void Tell(PlayerState state, NightSleepState sleep)
    {
        if (state.NightSleep == sleep)
        {
            return;
        }

        state.NightSleep = sleep;
        outbound.Pending.NightSleeps.Add((state.Session.ConnectionId, sleep));
    }
}
