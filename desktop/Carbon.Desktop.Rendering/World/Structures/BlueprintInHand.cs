// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Rendering.World.Structures;

/// <summary>
/// What the player is about to place, and how much of a material for it lies in the bag: the structure chosen in the build
/// palette, else the one of the held kit.
/// </summary>
internal static class BlueprintInHand
{
    /// <summary>Gets the structure that would be placed, if any.</summary>
    public static bool TryResolve(IWorldInventoryView world, BuildPaletteState? palette, out StructureKind type)
    {
        if (palette is { ToolMode: BuildToolMode.Place, SelectedStructure: not StructureKind.None })
        {
            type = palette.SelectedStructure;
            return true;
        }

        return world.TryGetHeldKit(out type);
    }

    /// <summary>Counts the items of a code in the bag; none for a code the catalog does not know.</summary>
    public static int CountInBag(IWorldInventoryView world, string itemCode)
    {
        if (!world.Items.Rules.ItemCatalog.TryGetByCode(itemCode, out ItemCatalogEntry? entry))
        {
            return 0;
        }

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);
        return PlayerInventoryLayout.CountItem(slots, entry.Id);
    }
}
