// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Farming;
using Carbon.Maps.Hydrology;

namespace Carbon.Maps.Building;

/// <summary>Whether the ground of a tile, the floor on it or the bridge over it carries a piece.</summary>
internal sealed class GroundRule
{
    private readonly BuildingGrid _grid;
    private readonly RecordBook _records;
    private readonly IConstructionEnvironment _environment;

    public GroundRule(BuildingGrid grid, RecordBook records, IConstructionEnvironment environment)
    {
        _grid = grid;
        _records = records;
        _environment = environment;
    }

    /// <summary>Judges one tile of a footprint whose anchor stands at <paramref name="anchorHeight"/>.</summary>
    public BuildOutcomeCode Judge(StructureDefinition definition, int x, int y, byte anchorHeight)
    {
        MapTile terrain = _environment.GetTerrain(x, y);
        bool hasBridgeFloor = _grid.Bridges.IsBridge(_grid.TryGetStructure(x, y, out StructureTile top) && !top.IsDestroyed ? top.Type : StructureKind.None) ||
            (_records.TryGetRecord(x, y, out StructureRecord below) && _grid.Bridges.IsBridge(below.FloorBeneath));
        TerrainAffordance affordance = BuildingFoundation.GetAffordance(terrain.Biome);
        if (affordance == TerrainAffordance.None &&
            !hasBridgeFloor &&
            !(definition.IsBridge && terrain.Biome == Biomes.BiomeKind.ShallowWater))
        {
            return BuildOutcomeCode.BlockedByWater;
        }

        // Over water only a bridge replaces a bridge: any other floor would sink what stands there.
        if (hasBridgeFloor && WaterWading.IsWater(terrain.Biome) && definition.Category == StructureCategory.Floor && !definition.IsBridge)
        {
            return BuildOutcomeCode.BlockedByWater;
        }

        if (terrain.IsSolid || terrain.HeightLevel != anchorHeight)
        {
            return BuildOutcomeCode.BlockedByCliff;
        }

        // ADR-192 D1: a finished floor carries whatever stands on it; a floor itself still asks the ground.
        if (!hasBridgeFloor &&
            !(definition.Category != StructureCategory.Floor && this.HasFloor(x, y)) &&
            !(definition.IsBridge && terrain.Biome == Biomes.BiomeKind.ShallowWater) &&
            affordance < definition.Affordance)
        {
            return BuildOutcomeCode.InsufficientAffordance;
        }

        if (FarmingRules.IsFarmStructure(definition.Type) && !BuildingFoundation.IsFarmland(terrain.Biome))
        {
            return BuildOutcomeCode.InsufficientAffordance;
        }

        return BuildOutcomeCode.Ok;
    }

    // A finished floor on the tile, seen or under a piece.
    private bool HasFloor(int x, int y) =>
        (_grid.TryGetStructure(x, y, out StructureTile top) && !top.IsDestroyed && top.Category == StructureCategory.Floor) ||
        (_records.TryGetRecord(x, y, out StructureRecord record) && record.FloorBeneath != StructureKind.None);
}
