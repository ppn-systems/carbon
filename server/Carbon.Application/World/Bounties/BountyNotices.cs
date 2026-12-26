// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Social;

namespace Carbon.Application.World.Bounties;

/// <summary>The lines a player reads about their contracts, sent with the tick. Call under the world lock.</summary>
internal sealed class BountyNotices(OutboundTickBuffer outbound, IWorldClock clock)
{
    public void QueueLocked(ulong connectionId, SystemNoticeKind kind, params string[] args)
    {
        int offset = outbound.Pending.Recipients.Count;
        outbound.Pending.Recipients.Add(connectionId);
        outbound.Pending.SystemNotices.Add(new OutboundSystemNotice(offset, 1, kind, args, clock.CurrentTick));
    }
}
