// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics;
using System.Numerics;
using Carbon.Contracts.Maps;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Farming;
using Carbon.Desktop.Abstractions.World.Interaction;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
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
    public static int Collect(IWorldSession session, Span<InteractionCandidate> output)
    {
        if (session.FarmPlots is not { Rules: { } rules } plots || session.StructureDefinitions is not { } structures)
        {
            return 0;
        }

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        session.CopyInventorySlots(slots);
        ItemSlot held = session.SelectedHotbarSlot < slots.Length ? slots[session.SelectedHotbarSlot] : ItemSlot.Empty;
        ItemCatalogEntry? item = !held.IsEmpty && session.Items.Rules.ItemCatalog.TryGet(held.ItemId, out ItemCatalogEntry? found) ? found : null;
        bool can = item is not null && string.Equals(item.Code, rules.WateringCan, StringComparison.Ordinal);

        Vector2 player = session.LocalPlayerInterpolatedPosition;
        float tile = session.ChunkWorld.TileSize;
        double now = Stopwatch.GetElapsedTime(0).TotalSeconds;
        bool raining = session.AuthoritativeWeather is { } weather && weather != WeatherKind.Clear;
        int reach = structures.Rules.BuilderReachTiles;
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
                if (session.ChunkWorld.Buildings.TryGetStructure(x, y, out StructureTile structure) &&
                    !structure.IsDestroyed && structure.Type == StructureKind.FarmPlot)
                {
                    if (plots.TryGet(x, y, now, raining, out FarmPlotView plot))
                    {
                        kind = Choose(rules, in plot, item, held, can);
                    }
                }
                else if (can && item is not null && held.Durability < MaxDurability(session, held.ItemId) &&
                    session.ChunkWorld.GetWaterTierAt(centre) != WaterDepthTier.Dry)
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

    private static float MaxDurability(IWorldSession session, uint itemId) =>
        session.Items.Rules.Items.TryGet(itemId, out ItemArchetype? definition) ? definition.MaxDurability : 0f;
}
