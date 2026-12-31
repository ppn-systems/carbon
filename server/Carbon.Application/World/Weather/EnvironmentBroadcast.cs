// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Abstractions.World.Snapshots.Environment;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;

namespace Carbon.Application.World.Weather;

/// <summary>Stages the world's environment for every player. Call under the world lock.</summary>
internal sealed class EnvironmentBroadcast(PlayerRegistry players, OutboundTickBuffer outbound)
{
    /// <summary>Queues <paramref name="snapshot"/> for every player.</summary>
    public void QueueLocked(in WorldEnvironmentSnapshot snapshot)
    {
        foreach (KeyValuePair<ulong, PlayerState> pair in players.Everyone)
        {
            outbound.Pending.EnvironmentSyncs.Add((pair.Key, snapshot));
        }
    }
}
