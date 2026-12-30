// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.Replication;
using Carbon.Items.Containers;

namespace Carbon.Application.World.Farming.Harvesting;

/// <summary>What the work of a hand changed in the bag, told to its player. Call under the world lock.</summary>
internal sealed class HandBag
{
    private readonly BagReplicator _replicator;
    private readonly ICharacterChanges _changes;

    public HandBag(BagReplicator replicator, ICharacterChanges changes)
    {
        _replicator = replicator;
        _changes = changes;
    }

    public void Stage(PlayerState state, ReadOnlySpan<ItemSlot> before) =>
        _changes.MarkDirty(state, inventoryChanged: _replicator.Stage(state, before) > 0);
}
