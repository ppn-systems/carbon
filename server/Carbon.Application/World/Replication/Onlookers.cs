// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Runtime.InteropServices;
using Carbon.Application.World.Players;

namespace Carbon.Application.World.Replication;

/// <summary>
/// The others of a player: those who know them, without themselves, written into the recipients of the tick. Called only
/// under the world lock; the tick allocates nothing here.
/// </summary>
internal sealed class Onlookers(SpatialAoiTracker visibility, OutboundTickBuffer outbound)
{
    private readonly List<ulong> _knowers = new(64);

    /// <summary>
    /// Stages the recipients of a message about <paramref name="player"/>. <see langword="false"/> with nobody near, and
    /// then nothing is staged.
    /// </summary>
    public bool TryStageLocked(PlayerState player, out int offset, out int count)
    {
        visibility.CollectKnowers(player.Session.PlayerNetworkId, _knowers);
        _ = _knowers.Remove(player.Session.ConnectionId);

        OutboundBatch pending = outbound.Pending;
        offset = pending.Recipients.Count;
        count = _knowers.Count;
        pending.Recipients.AddRange(CollectionsMarshal.AsSpan(_knowers));
        return count > 0;
    }
}
