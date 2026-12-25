// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Items.Containers;

namespace Carbon.Application.World.Pets;

/// <summary>What pets take out of their owner's bag: taming bait and food. Call under the world lock.</summary>
internal sealed class PetBag
{
    private readonly IBagLocks _bags;
    private readonly OutboundTickBuffer _outbound;

    public PetBag(IBagLocks bags, OutboundTickBuffer outbound)
    {
        _bags = bags;
        _outbound = outbound;
    }

    public bool IsLocked(PlayerState owner) => _bags.IsBagLocked(owner.Session.ConnectionId);

    /// <summary>Takes one item out of <paramref name="bagSlot"/> and tells the owner what is left there.</summary>
    public bool TryTakeOne(PlayerState owner, int bagSlot)
    {
        if (!owner.Inventory.TryConsumeOne(bagSlot, out ItemSlot left))
        {
            return false;
        }

        _outbound.Pending.SlotChanges.Add(new OutboundSlotChange(owner.Session.ConnectionId, (byte)bagSlot, left));
        return true;
    }
}
