// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Items.Crafting;
using Carbon.Items.Repair;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Progression.Actors;

namespace Carbon.Application.World.Inventory;

/// <summary>
/// Where crafting, forging and repairs may happen: the built stations (anvil, workbench, stove, campfire) and the
/// station NPCs (forge artisan, shrine keeper) in reach of a position. Read-only; called under the world lock.
/// </summary>
internal sealed class CraftingVenueQuery
{
    private readonly BuildingGrid _buildings;
    private readonly float _tileSize;
    private readonly Func<Vector2, float, NpcCapabilities, bool> _hasNearbyNpc;

    public CraftingVenueQuery(BuildingGrid buildings, float tileSize, Func<Vector2, float, NpcCapabilities, bool> hasNearbyNpc)
    {
        _buildings = buildings ?? throw new ArgumentNullException(nameof(buildings));
        _tileSize = tileSize;
        _hasNearbyNpc = hasNearbyNpc ?? throw new ArgumentNullException(nameof(hasNearbyNpc));
    }

    /// <summary>
    /// Checks whether <paramref name="station"/> can be used at <paramref name="worldPos"/>: hand recipes anywhere; forge at
    /// an anvil or forge-artisan NPC; workbench at a built workbench; stove at a built stove or campfire; alchemy at a
    /// shrine keeper; furnace recipes never (a placed furnace smelts them, ADR-053).
    /// </summary>
    public bool IsCraftingStationAvailable(CraftingStation station, Vector2 worldPos) => station switch
    {
        CraftingStation.None => true,
        CraftingStation.Forge => this.IsNearForgeStation(worldPos),
        CraftingStation.Workbench => this.IsNearStructure(worldPos, StructureKind.Workbench, StructureKind.Workbench),
        CraftingStation.Stove => this.IsNearStructure(worldPos, StructureKind.Stove, StructureKind.Campfire) ||
                                 this.IsNearStructure(worldPos, StructureKind.CookingPot, StructureKind.CookingPot),
        CraftingStation.Alchemy => _hasNearbyNpc(worldPos, StationReach.NpcPx * StationReach.NpcPx, NpcCapabilities.Shrine) ||
                                   this.IsNearStructure(worldPos, StructureKind.AlchemyBench, StructureKind.AlchemyBench),
        CraftingStation.Furnace => false, // furnace recipes are never instant crafts: the furnace smelts them over time (ADR-053)
        _ => false,
    };

    /// <summary>Gets whether a forge-artisan NPC or an intact forge anvil is within reach of <paramref name="worldPos"/>.</summary>
    public bool IsNearForgeStation(Vector2 worldPos) =>
        _hasNearbyNpc(worldPos, StationReach.NpcPx * StationReach.NpcPx, NpcCapabilities.ForgeArtisan) ||
        this.IsNearStructure(worldPos, StructureKind.ForgeAnvil, StructureKind.ForgeAnvil);

    /// <summary>
    /// Gets the tier of the <paramref name="venue"/> in reach of <paramref name="worldPos"/> (ADR-028): a blacksmith
    /// (forge-artisan NPC) for <see cref="RepairVenue.Blacksmith"/>; an intact forge anvil, else a workbench, for
    /// <see cref="RepairVenue.Station"/>. Reach and tiers come from <c>repair.json → stations</c>. <c>0</c> when none is in reach.
    /// </summary>
    public int GetRepairStationTier(Vector2 worldPos, RepairVenue venue, RepairTable table)
    {
        ArgumentNullException.ThrowIfNull(table);
        float reach = table.BlacksmithReach;
        return venue switch
        {
            RepairVenue.Blacksmith => _hasNearbyNpc(worldPos, reach * reach, NpcCapabilities.ForgeArtisan) ? table.BlacksmithTier : 0,
            RepairVenue.Station when this.IsNearStructure(worldPos, StructureKind.ForgeAnvil, table.StationReachTiles) => table.ForgeAnvilTier,
            RepairVenue.Station when this.IsNearStructure(worldPos, StructureKind.Workbench, table.StationReachTiles) => table.WorkbenchTier,
            RepairVenue.None or RepairVenue.Station or RepairVenue.Blacksmith => 0,
            _ => 0,
        };
    }

    private bool IsNearStructure(Vector2 worldPos, StructureKind first, StructureKind second) =>
        StationReach.IsNearStructure(_buildings, worldPos, _tileSize, first, second, StationReach.StructureTiles);

    private bool IsNearStructure(Vector2 worldPos, StructureKind type, int reachTiles) =>
        StationReach.IsNearStructure(_buildings, worldPos, _tileSize, type, type, reachTiles);
}
