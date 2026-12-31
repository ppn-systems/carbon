// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Core;
using Carbon.Application.World.Loot;
using Carbon.Items.Containers;

namespace Carbon.Application.World.Persistence.Handover;

/// <summary>Puts a stack in a bag; what no longer fits drops at the owner's feet and stays the owner's.</summary>
internal sealed class BagSpill(GroundLootService groundLoot, WorldTables tables)
{
    public void Put(InventoryContainer bag, ItemSlot stack, int bagSlot, Vector2 position, Guid ownerCharacterId, ulong ownerNetworkId)
    {
        int left = StackTransfer.PutInBag(bag, in stack, bagSlot, tables.ItemRules.GetMaxStackSize((ushort)stack.ItemId));
        if (left > 0)
        {
            ItemSlot rest = stack with { Quantity = left };
            groundLoot.SpawnReward(position, in rest, ownerCharacterId, ownerNetworkId);
        }
    }
}
