// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.Replication;
using Carbon.Items.Containers;

namespace Carbon.Application.World.Admin.Acts;

/// <summary>Tells a player and the save what an operator changed in a bag. Call under the world lock.</summary>
internal sealed class AdminBagChanges(BagReplicator replicator, ICharacterChanges characters)
{
    /// <summary>Stages every slot that differs from <paramref name="before"/>.</summary>
    public void StageLocked(PlayerState state, ReadOnlySpan<ItemSlot> before)
    {
        if (replicator.Stage(state, before) > 0)
        {
            characters.MarkDirty(state, inventoryChanged: true);
        }
    }
}
