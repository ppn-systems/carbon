// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Items;

namespace Carbon.Application.World.Fishing;

/// <summary>Tells a fisher what became of the line.</summary>
internal sealed class FishingStatuses(OutboundTickBuffer outbound)
{
    public void QueueLocked(ulong connectionId, FishingPhase phase, int tileX, int tileY, uint itemId = 0U) =>
        outbound.Pending.FishingStatuses.Add(new OutboundFishingStatus(connectionId, phase, tileX, tileY, itemId));
}
