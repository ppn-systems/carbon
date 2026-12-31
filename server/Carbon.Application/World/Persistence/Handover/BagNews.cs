// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Economy.Handover;
using Carbon.Items.Containers;

namespace Carbon.Application.World.Persistence.Handover;

/// <summary>Tells a player what a handover took, and marks the bag to be saved. Under the world lock.</summary>
internal sealed class BagNews(BagReplicator replicator, Action<PlayerState> markInventoryDirty)
{
    /// <param name="state">The player.</param>
    /// <param name="before">The slots as they were; empty when nothing left the bag.</param>
    /// <param name="handover">What was taken.</param>
    public void Tell(PlayerState state, ReadOnlySpan<ItemSlot> before, GoodsHandover handover)
    {
        if (handover.Leaving.Count > 0)
        {
            _ = replicator.Stage(state, before);
        }

        if (handover.Paid.Count > 0)
        {
            replicator.StageWallet(state);
        }

        if (handover.Leaving.Count > 0 || handover.Paid.Count > 0)
        {
            markInventoryDirty(state);
        }
    }
}
