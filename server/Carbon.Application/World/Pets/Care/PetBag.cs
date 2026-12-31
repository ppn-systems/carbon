// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Economy;
using Carbon.Application.World.Replication;

namespace Carbon.Application.World.Pets.Care;

/// <summary>What pets take out of their owner's bag: taming bait and food. Call under the world lock.</summary>
internal sealed class PetBag
{
    private readonly BagLocks _bags;
    private readonly BagReplicator _replicator;

    public PetBag(BagLocks bags, BagReplicator replicator)
    {
        _bags = bags;
        _replicator = replicator;
    }

    public bool IsLocked(PlayerState owner) => _bags.IsBagLocked(owner.Session.ConnectionId);

    /// <summary>Takes one item out of <paramref name="bagSlot"/> and tells the owner what is left there.</summary>
    public bool TryTakeOne(PlayerState owner, int bagSlot)
    {
        if (!owner.Inventory.TryConsumeOne(bagSlot, out _))
        {
            return false;
        }

        _replicator.StageSlot(owner, (byte)bagSlot);
        return true;
    }
}
