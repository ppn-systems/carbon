// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Common.Worlds;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Generators;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;

namespace Carbon.Items.Catalog;

/// <summary>
/// Mounts held on the hotbar (ADR-105). The server and client prediction both ask here, so they move a rider at the
/// same speed. Duels, guild war and the <see cref="UnsaddledEffectKey"/> status are judged by each side from its own
/// state.
/// </summary>
public static class MountRules
{
    /// <summary>The status a hit puts on a player with a mount (ADR-105 D4).</summary>
    public const string UnsaddledEffectKey = "unsaddled";

    /// <summary>Durability a mount loses per full minute ridden (ADR-105 D7).</summary>
    public const float WearPerMinute = 1f;

    /// <summary>
    /// Gets the speed, as a multiple of walking, of the mount in the selected hotbar slot; <c>0</c> when the slot holds
    /// none. A mount in the bag counts for nothing.
    /// </summary>
    public static float SpeedOf(ItemRules rules, InventoryContainer inventory, byte selectedHotbarSlot)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(inventory);
        if (selectedHotbarSlot >= PlayerInventoryLayout.HotbarCount || selectedHotbarSlot >= inventory.Capacity)
        {
            return 0f;
        }

        ItemSlot held = inventory.GetSlot(selectedHotbarSlot);
        return !held.IsEmpty && rules.Items.TryGet(held.ItemId, out ItemArchetype? def) ? def.MountSpeed : 0f;
    }

    /// <summary>Gets whether anything in the inventory is a mount, so a hit must keep its owner from getting on.</summary>
    public static bool CarriesMount(ItemRules rules, InventoryContainer inventory)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(inventory);
        for (int i = 0; i < inventory.Capacity; i++)
        {
            ItemSlot slot = inventory.GetSlot(i);
            if (!slot.IsEmpty && rules.Items.TryGet(slot.ItemId, out ItemArchetype? def) && def.MountSpeed > 0f)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Gets whether a mount can be ridden at a position: on dry land, outside caverns, the tower and every other dungeon
    /// world, and outside the guild war field (ADR-105 D5).
    /// </summary>
    public static bool AllowsRiding(ChunkWorld2D world, WorldKind kind, string generatorKind, Vector2 position)
    {
        ArgumentNullException.ThrowIfNull(world);
        return kind != WorldKind.Dungeon &&
            !string.Equals(generatorKind, WorldGeneratorFactory.WarfieldKind, StringComparison.OrdinalIgnoreCase) &&
            world.Water.GetWaterTierAt(position) == WaterDepthTier.Dry;
    }
}
