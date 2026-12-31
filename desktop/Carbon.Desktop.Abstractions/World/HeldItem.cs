// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;
using Carbon.Contracts.Items.Inventory;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Abstractions.World;

/// <summary>What the selected hotbar slot holds, read the one way.</summary>
public static class HeldItem
{
    /// <summary>Gets the archetype of the item in hand, when the slot holds one the catalog knows.</summary>
    /// <param name="world">Bag and catalog.</param>
    /// <param name="archetype">The item's archetype.</param>
    public static bool TryGetHeld(this IWorldInventoryView world, [NotNullWhen(true)] out ItemArchetype? archetype)
    {
        ArgumentNullException.ThrowIfNull(world);
        ItemSlot held = world.GetInventorySlot(world.SelectedHotbarSlot);
        archetype = null;
        return !held.IsEmpty && world.Items.Rules.Items.TryGet(held.ItemId, out archetype);
    }

    /// <summary>Gets the structure that the kit in hand places.</summary>
    /// <param name="world">Bag and catalog.</param>
    /// <param name="type">The structure.</param>
    public static bool TryGetHeldKit(this IWorldInventoryView world, out StructureKind type)
    {
        type = world.TryGetHeld(out ItemArchetype? item) && item.Category == ItemCategory.Placeable
            ? (StructureKind)item.PlaceableStructureType
            : StructureKind.None;
        return type != StructureKind.None;
    }
}
