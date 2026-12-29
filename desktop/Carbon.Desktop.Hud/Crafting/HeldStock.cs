// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>How much of an item a craft can draw on: what the bag holds and what storage in reach holds.</summary>
internal readonly record struct HeldStock(int Bag, int Stored)
{
    public int Total => this.Bag + this.Stored;

    public static HeldStock Of(IWorldReadModel world, ReadOnlySpan<ItemSlot> bag, uint itemId) =>
        new(PlayerInventoryLayout.CountItem(bag, itemId), world.CountInStorage(itemId));
}
