// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Items.Definitions;
using Carbon.Maps.Building.Storage;
using Carbon.Primitives.Random;

namespace Carbon.Economy.Chests;

/// <summary>One thing a chest may hold.</summary>
public readonly record struct ChestLootEntry(ItemCatalogEntry Item, int Weight, int Min, int Max)
{
    /// <summary>
    /// Makes the stack of this entry: a piece that wears gets an identity of its own and full durability, everything else
    /// a quantity of <see cref="Min"/> to <see cref="Max"/>.
    /// </summary>
    public StoredItemSlot RollStack(ref DeterministicRandom random)
    {
        if (this.Item.MaxDurability > 0f)
        {
            ulong instanceId = random.NextULong();
            return new StoredItemSlot(
                (ushort)this.Item.Id,
                Quantity: 1,
                InstanceId: instanceId == 0UL ? 1UL : instanceId,
                Durability: this.Item.MaxDurability);
        }

        int quantity = Math.Clamp(random.NextInt(this.Min, this.Max + 1), 1, Math.Max(1, this.Item.MaxStack));
        return new StoredItemSlot((ushort)this.Item.Id, quantity);
    }
}
