// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Entities.Growth;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Progression.Characters;
using Carbon.Progression.Config;

namespace Carbon.Desktop.Hud.Character.Attributes;

/// <summary>What a reset of the attributes gives back and asks for, read from the synced config and the bag.</summary>
internal static class AttributeRespec
{
    public static bool HasAllocatedSteps(IWorldCombatView combat)
    {
        ArgumentNullException.ThrowIfNull(combat);
        for (int i = 0; i < CharacterStatsPreview.Attributes.Length; i++)
        {
            if (combat.Growth.GetAttributePoints(CharacterStatsPreview.Attributes[i]) > 0U)
            {
                return true;
            }
        }

        return false;
    }

    public static ulong ComputeRefundPotential(IWorldCombatView combat, ProgressionConfig? cfg)
    {
        ArgumentNullException.ThrowIfNull(combat);
        if (cfg is null)
        {
            return 0UL;
        }

        Span<uint> steps = stackalloc uint[CharacterProgressionState.MaxAttributeSlots];
        for (int i = 0; i < CharacterStatsPreview.Attributes.Length; i++)
        {
            PrimaryAttributeId attribute = CharacterStatsPreview.Attributes[i];
            steps[(int)attribute] = combat.Growth.GetAttributePoints(attribute);
        }

        return cfg.AttributeSteps.ComputeTotalSpentPotential(steps);
    }

    public static int CountBackpackElixirs(IWorldInventoryView inventory)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ItemCatalog? catalog = inventory.Items?.Current;
        if (catalog is null)
        {
            return 0;
        }

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        inventory.CopyInventorySlots(slots);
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
