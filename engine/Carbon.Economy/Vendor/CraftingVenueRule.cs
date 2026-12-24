// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Items.Crafting;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Progression.Actors;

namespace Carbon.Economy.Vendor;

/// <summary>
/// Which built station or station NPC serves each <see cref="CraftingStation"/>, shared by the server's checks and the
/// client's display so they agree. Reach is <see cref="StationReach"/>'s. Allocation-free.
/// </summary>
public static class CraftingVenueRule
{
    /// <summary>
    /// Returns whether <paramref name="station"/> can be used at <paramref name="worldPos"/>: hand recipes anywhere; forge at
    /// an anvil or forge-artisan NPC; workbench at a built workbench; stove at a built stove, campfire or cooking pot;
    /// alchemy at a shrine keeper or alchemy bench; furnace recipes never (a placed furnace smelts them, ADR-053).
    /// </summary>
    /// <param name="station">The recipe's station.</param>
    /// <param name="buildings">Built structures.</param>
    /// <param name="worldPos">The crafter's position in world units.</param>
    /// <param name="tileSize">World units per tile.</param>
    /// <param name="hasNearbyNpc">Whether an NPC with the capability stands within the squared radius of the position.</param>
    public static bool IsAvailable(
        CraftingStation station,
        IReadOnlyBuildingGrid buildings,
        Vector2 worldPos,
        float tileSize,
        Func<Vector2, float, NpcCapabilities, bool> hasNearbyNpc)
    {
        ArgumentNullException.ThrowIfNull(buildings);
        ArgumentNullException.ThrowIfNull(hasNearbyNpc);
        return station switch
        {
            CraftingStation.None => true,
            CraftingStation.Forge => hasNearbyNpc(worldPos, StationReach.NpcPx * StationReach.NpcPx, NpcCapabilities.ForgeArtisan) ||
                                     IsBuilt(StructureKind.ForgeAnvil, StructureKind.ForgeAnvil, buildings, worldPos, tileSize),
            CraftingStation.Workbench => IsBuilt(StructureKind.Workbench, StructureKind.Workbench, buildings, worldPos, tileSize),
            CraftingStation.Stove => IsBuilt(StructureKind.Stove, StructureKind.Campfire, buildings, worldPos, tileSize) ||
                                     IsBuilt(StructureKind.CookingPot, StructureKind.CookingPot, buildings, worldPos, tileSize),
            CraftingStation.Alchemy => hasNearbyNpc(worldPos, StationReach.NpcPx * StationReach.NpcPx, NpcCapabilities.Shrine) ||
                                       IsBuilt(StructureKind.AlchemyBench, StructureKind.AlchemyBench, buildings, worldPos, tileSize),
            CraftingStation.Furnace => false,
            _ => false,
        };
    }

    /// <summary>The station a built structure serves; <see cref="CraftingStation.None"/> for anything else.</summary>
    /// <param name="kind">Structure.</param>
    public static CraftingStation StationOf(StructureKind kind) =>
        kind is StructureKind.ForgeAnvil ? CraftingStation.Forge
        : kind is StructureKind.Workbench ? CraftingStation.Workbench
        : kind is StructureKind.Stove or StructureKind.Campfire or StructureKind.CookingPot ? CraftingStation.Stove
        : kind is StructureKind.AlchemyBench ? CraftingStation.Alchemy
        : CraftingStation.None;

    private static bool IsBuilt(StructureKind first, StructureKind second, IReadOnlyBuildingGrid buildings, Vector2 worldPos, float tileSize) =>
        StationReach.IsNearStructure(buildings, worldPos, tileSize, first, second, StationReach.StructureTiles);
}
