// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Maps.Farming;
using Carbon.Desktop.Abstractions.World.Exploration;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Farming;
using Carbon.Maps.Hydrology;

namespace Carbon.Desktop.Gameplay.Interaction;

/// <summary>
/// What the interact key can do on the plots around the player (ADR-103), from the held item and the plot: harvest a ripe
/// crop, else plant the held seed, water with the can, or clear with the hoe. Also filling the can at water.
/// </summary>
internal static class FarmInteraction
{
    /// <summary>Adds the farm candidates and returns how many.</summary>
    public static int Collect(IWorldTerrainView terrain, IWorldConstructionView construction, IWorldInventoryView inventory, Span<InteractionCandidate> output)
    {
        if (terrain.Farming.Plots is not { Rules: { } rules } plots || construction.StructureDefinitions is not { } structures)
        {
            return 0;
        }

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        inventory.CopyInventorySlots(slots);
        ItemSlot held = inventory.SelectedHotbarSlot < slots.Length ? slots[inventory.SelectedHotbarSlot] : ItemSlot.Empty;
        ItemCatalogEntry? item = !held.IsEmpty && inventory.Items.Rules.ItemCatalog.TryGet(held.ItemId, out ItemCatalogEntry? found) ? found : null;
        bool can = item is not null && string.Equals(item.Code, rules.WateringCan, StringComparison.Ordinal);

        Vector2 player = terrain.LocalPlayerInterpolatedPosition;
        float tile = terrain.ChunkWorld.TileSize;
        double now = Stopwatch.GetElapsedTime(0).TotalSeconds;
        int reach = structures.Rules.BuilderReachTiles;
        ThingReach work = new(reach, ReachMeasure.TileSquare);
        float radius = (reach + 0.5f) * tile;
        int px = (int)MathF.Floor(player.X / tile);
        int py = (int)MathF.Floor(player.Y / tile);
        int count = 0;
        for (int y = py - reach; y <= py + reach; y++)
        {
            for (int x = px - reach; x <= px + reach && count < output.Length; x++)
            {
                Vector2 centre = new((x + 0.5f) * tile, (y + 0.5f) * tile);
                InteractionKind kind = InteractionKind.None;
                if (terrain.ChunkWorld.Buildings.TryGetStructure(x, y, out StructureTile structure) &&
                    !structure.IsDestroyed && structure.Type == StructureKind.FarmPlot)
                {
                    // Work on a plot asks what stands between; filling a can asks distance alone (ADR-174).
                    if (terrain.ChunkWorld.Hand.ReachesTile(player, x, y, work) && plots.TryGet(x, y, now, out FarmPlotView plot))
                    {
                        kind = Choose(rules, in plot, item, held, can);
                    }
                }
                else if (can && item is not null && held.Durability < MaxDurability(inventory, held.ItemId) &&
                    terrain.ChunkWorld.Water.GetWaterTierAt(centre) != WaterDepthTier.Dry)
                {
                    kind = InteractionKind.FarmFill;
                }

                if (kind != InteractionKind.None)
                {
                    output[count++] = new InteractionCandidate(new InteractionTarget(kind, centre, 0UL, x, y), radius);
                }
            }
        }

        return count;
    }

    /// <summary>
    /// The plot whose state to show: the one under the cursor if in reach, else the one the key is on, else the nearest.
    /// </summary>
    public static FarmPlotView? Shown(IWorldTerrainView terrain, IWorldConstructionView construction, Vector2? aim, in InteractionTarget current)
    {
        if (terrain.Farming.Plots is not { Rules: not null } plots || construction.StructureDefinitions is not { } structures)
        {
            return null;
        }

        Vector2 player = terrain.LocalPlayerInterpolatedPosition;
        float tile = terrain.ChunkWorld.TileSize;
        double now = Stopwatch.GetElapsedTime(0).TotalSeconds;
        int reach = structures.Rules.BuilderReachTiles;
        int px = (int)MathF.Floor(player.X / tile);
        int py = (int)MathF.Floor(player.Y / tile);
        if (aim is { } point)
        {
            int ax = (int)MathF.Floor(point.X / tile);
            int ay = (int)MathF.Floor(point.Y / tile);
            if (Math.Abs(ax - px) <= reach && Math.Abs(ay - py) <= reach && plots.TryGet(ax, ay, now, out FarmPlotView aimed))
            {
                return aimed;
            }
        }

        if (current.Exists && plots.TryGet(current.TileX, current.TileY, now, out FarmPlotView targeted))
        {
            return targeted;
        }

        FarmPlotView? nearest = null;
        float best = float.MaxValue;
        for (int y = py - reach; y <= py + reach; y++)
        {
            for (int x = px - reach; x <= px + reach; x++)
            {
                float distance = Vector2.DistanceSquared(player, new Vector2((x + 0.5f) * tile, (y + 0.5f) * tile));
                if (distance < best && plots.TryGet(x, y, now, out FarmPlotView view))
                {
                    nearest = view;
                    best = distance;
                }
            }
        }

        return nearest;
    }

    private static InteractionKind Choose(FarmingRules rules, in FarmPlotView plot, ItemCatalogEntry? item, ItemSlot held, bool can)
    {
        if (plot.Crop != CropKind.None && plot.Stage == FarmingRules.RipeStage)
        {
            return InteractionKind.FarmHarvest;
        }

        if (plot.Crop == CropKind.None && item is not null && rules.TryGetCropOfSeed(item.Code, out _))
        {
            return InteractionKind.FarmPlant;
        }

        if (can && held.Durability >= 1f && !plot.Watered)
        {
            return InteractionKind.FarmWater;
        }

        return plot.Crop != CropKind.None && item is not null && string.Equals(item.Code, rules.Hoe, StringComparison.Ordinal)
            ? InteractionKind.FarmClear
            : InteractionKind.None;
    }

    private static float MaxDurability(IWorldInventoryView inventory, uint itemId) =>
        inventory.Items.Rules.Items.TryGet(itemId, out ItemArchetype? definition) ? definition.MaxDurability : 0f;
}
