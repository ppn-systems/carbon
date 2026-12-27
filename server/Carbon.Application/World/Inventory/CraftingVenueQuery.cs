// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Economy.Vendor;
using Carbon.Items.Crafting;
using Carbon.Items.Repair;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Rooms;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;
using Carbon.Progression.Actors;

namespace Carbon.Application.World.Inventory;

/// <summary>
/// Where crafting, forging and repairs may happen: the built stations (anvil, workbench, stove, campfire) and the
/// station NPCs (forge artisan, shrine keeper) in reach of a position. Read-only; called under the world lock.
/// </summary>
internal sealed class CraftingVenueQuery
{
    private readonly BuildingGrid _buildings;
    private readonly HandRule _hand;
    private readonly float _tileSize;
    private readonly Func<Vector2, float, NpcCapabilities, bool> _hasNearbyNpc;

    public CraftingVenueQuery(ChunkWorld2D world, float tileSize, Func<Vector2, float, NpcCapabilities, bool> hasNearbyNpc)
    {
        ArgumentNullException.ThrowIfNull(world);
        _buildings = world.Buildings;
        _hand = world.Hand;
        _tileSize = tileSize;
        _hasNearbyNpc = hasNearbyNpc ?? throw new ArgumentNullException(nameof(hasNearbyNpc));
    }

    /// <summary>Checks whether <paramref name="station"/> can be used at <paramref name="worldPos"/> (<see cref="CraftingVenueRule"/>).</summary>
    public bool IsCraftingStationAvailable(CraftingStation station, Vector2 worldPos) =>
        CraftingVenueRule.IsAvailable(station, _hand, worldPos, _hasNearbyNpc);

    /// <summary>Gets whether a forge-artisan NPC or an intact forge anvil is within reach of <paramref name="worldPos"/>.</summary>
    public bool IsNearForgeStation(Vector2 worldPos) => this.IsCraftingStationAvailable(CraftingStation.Forge, worldPos);

    /// <summary>
    /// Gets the tier of the <paramref name="venue"/> in reach of <paramref name="worldPos"/> (ADR-028): a blacksmith
    /// (forge-artisan NPC) for <see cref="RepairVenue.Blacksmith"/>; an intact forge anvil, else a workbench, for
    /// <see cref="RepairVenue.Station"/>. Reach and tiers come from <c>repair.json → stations</c>. <c>0</c> when none is in reach.
    /// </summary>
    public int GetRepairStationTier(Vector2 worldPos, RepairVenue venue, RepairTable table)
    {
        ArgumentNullException.ThrowIfNull(table);
        float reach = table.Stations.BlacksmithReach;
        return venue switch
        {
            RepairVenue.Blacksmith => _hasNearbyNpc(worldPos, reach * reach, NpcCapabilities.ForgeArtisan) ? table.Stations.Blacksmith : 0,
            RepairVenue.Station when this.IsNearStructure(worldPos, StructureKind.ForgeAnvil, table.Stations.StationReachTiles) => table.Stations.ForgeAnvil,
            RepairVenue.Station when this.IsNearStructure(worldPos, StructureKind.Workbench, table.Stations.StationReachTiles) => table.Stations.Workbench,
            RepairVenue.None or RepairVenue.Station or RepairVenue.Blacksmith => 0,
            _ => 0,
        };
    }

    /// <summary>Gets how much more a craft at <paramref name="worldPos"/> teaches: more inside a workshop.</summary>
    public float GetCraftExperienceScale(Vector2 worldPos)
    {
        int tileX = (int)MathF.Floor(worldPos.X / _tileSize);
        int tileY = (int)MathF.Floor(worldPos.Y / _tileSize);
        return RoomRoleClassifier.Classify(_buildings, tileX, tileY).Role == RoomRole.Workshop ? 1.25f : 1f;
    }

    private bool IsNearStructure(Vector2 worldPos, StructureKind type, int reachTiles) =>
        _hand.TryFindPiece(worldPos, type, type, new ThingReach(reachTiles, ReachMeasure.TileSquare), out _, out _);
}
