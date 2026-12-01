// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;

namespace Carbon.Maps.Building.Placement;

/// <summary>
/// Domain service evaluating terrain affordance and structural placement validity.
/// Governs foundation rules, terrain bearing capacity, and environmental obstacle clearance.
/// Zero heap allocations.
/// </summary>
public static class BuildingFoundation
{
    /// <summary>
    /// Resolves the terrain load-bearing affordance provided by a biome type.
    /// </summary>
    /// <param name="biome">The biome type of the terrain tile.</param>
    /// <returns>The affordance rating.</returns>
    public static TerrainAffordance GetAffordance(BiomeType biome) => biome switch
    {
        BiomeType.DeepOcean or BiomeType.ShallowWater or BiomeType.SkyAbyss => TerrainAffordance.None,
        BiomeType.DuneDesert or BiomeType.MistySwamp or BiomeType.BeachSand => TerrainAffordance.Medium,
        BiomeType.LushPlains or BiomeType.AncientForest or BiomeType.RedMesa or
        BiomeType.TropicalJungle or BiomeType.FrozenTundra or BiomeType.VolcanicAshland or
        BiomeType.AlpinePeaks or BiomeType.Savanna or BiomeType.BlossomWoods => TerrainAffordance.Heavy,
        _ => TerrainAffordance.Heavy
    };

    /// <summary>
    /// Resolves the minimum terrain affordance required to construct a structure type.
    /// </summary>
    /// <param name="type">The blueprint structure type.</param>
    /// <returns>Minimum affordance rating required.</returns>
    public static TerrainAffordance GetRequiredAffordance(StructureType type) => type switch
    {
        StructureType.None => TerrainAffordance.None,
        StructureType.WoodFloor or StructureType.StoneFloor => TerrainAffordance.Light,
        StructureType.WoodWall or StructureType.WoodDoor or StructureType.ForgeAnvil or StructureType.Furnace => TerrainAffordance.Medium,
        StructureType.StoneWall or StructureType.StoneDoor or StructureType.RoofPillar => TerrainAffordance.Heavy,
        StructureType.MetalWall or StructureType.MetalDoor => TerrainAffordance.Heavy,
        StructureType.Campfire => TerrainAffordance.Light,
        StructureType.Workbench or StructureType.Stove or StructureType.WoodChest or StructureType.WoodBed => TerrainAffordance.Medium,
        StructureType.WoodTable or StructureType.WoodShelf or StructureType.MarketStall => TerrainAffordance.Medium,
        StructureType.PlankDeck => TerrainAffordance.Light,
        StructureType.SandstoneWall => TerrainAffordance.Medium,
        StructureType.WoodBridge => TerrainAffordance.None,
        StructureType.WoodFence or StructureType.Barricade or StructureType.SpikeTrap => TerrainAffordance.Medium,
        StructureType.AirshipBalloon => TerrainAffordance.Light,
        _ => TerrainAffordance.Heavy
    };

    /// <summary>
    /// Evaluates whether a structure blueprint can be successfully placed on a tile.
    /// </summary>
    /// <param name="affordance">The terrain affordance of the tile.</param>
    /// <param name="type">The structure blueprint type to construct.</param>
    /// <param name="hasSolidNaturalObstacle">Whether a solid natural prop (trunk, ore) occupies this tile.</param>
    /// <param name="hasExistingStructure">Whether another constructed structure already occupies this tile.</param>
    /// <returns>The placement validation status.</returns>
    public static PlacementValidationOutcome ValidatePlacement(
        TerrainAffordance affordance,
        StructureType type,
        bool hasSolidNaturalObstacle,
        bool hasExistingStructure)
    {
        if (hasExistingStructure)
        {
            return PlacementValidationOutcome.BlockedByExistingStructure;
        }

        if (hasSolidNaturalObstacle)
        {
            return PlacementValidationOutcome.BlockedByNaturalObstacle;
        }

        if (affordance == TerrainAffordance.None)
        {
            return PlacementValidationOutcome.BlockedByWater;
        }

        TerrainAffordance required = GetRequiredAffordance(type);
        if (affordance < required)
        {
            return PlacementValidationOutcome.InsufficientAffordance;
        }

        return PlacementValidationOutcome.Success;
    }
}
