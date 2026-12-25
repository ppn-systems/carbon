// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Progression.Config;

namespace Carbon.Desktop.Hud.Character;

/// <summary>What a reset of the attributes gives back and asks for, read from the synced config and the bag.</summary>
internal static class AttributeRespec
{
    public static bool HasAllocatedSteps(IWorldCombatView world)
    {
        ArgumentNullException.ThrowIfNull(world);
        for (int i = 0; i < CharacterStatsPreview.Attributes.Length; i++)
        {
            if (world.GetAttributePoints(CharacterStatsPreview.Attributes[i]) > 0U)
            {
                return true;
            }
        }

        return false;
    }

    public static ulong ComputeRefundPotential(IWorldCombatView world, ProgressionConfig? cfg)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (cfg is null)
        {
            return 0UL;
        }

        UInt128 total = 0;
        for (int i = 0; i < CharacterStatsPreview.Attributes.Length; i++)
        {
            PrimaryAttributeId attr = CharacterStatsPreview.Attributes[i];
            uint steps = world.GetAttributePoints(attr);
            if (steps > 0U && cfg.Attributes.Get(attr) is not null)
            {
                total += cfg.GetAttributeCost(attr).ComputeBatchCost(0U, steps);
            }
        }

        return total >= ulong.MaxValue ? ulong.MaxValue : (ulong)total;
    }

    public static int CountBackpackElixirs(IWorldReadModel world)
    {
        ArgumentNullException.ThrowIfNull(world);
        ItemCatalog? catalog = world.Items?.Current;
        if (catalog is null)
        {
            return 0;
        }

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);
        int total = 0;
        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            ItemSlot slot = slots[i];
            if (!slot.IsEmpty &&
                slot.Quantity > 0 &&
                catalog.TryGet(slot.ItemId, out ItemCatalogEntry? entry) &&
                entry is { ResetsAttributes: true })
            {
                total += slot.Quantity;
            }
        }

        return total;
    }
}
