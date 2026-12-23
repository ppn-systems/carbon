// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;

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
    public static TerrainAffordance GetAffordance(BiomeKind biome) => biome switch
    {
        BiomeKind.DeepOcean or BiomeKind.ShallowWater or BiomeKind.SkyAbyss => TerrainAffordance.None,
        BiomeKind.DuneDesert or BiomeKind.MistySwamp or BiomeKind.BeachSand => TerrainAffordance.Medium,
        BiomeKind.LushPlains or BiomeKind.AncientForest or BiomeKind.RedMesa or
        BiomeKind.TropicalJungle or BiomeKind.FrozenTundra or BiomeKind.VolcanicAshland or
        BiomeKind.AlpinePeaks or BiomeKind.Savanna or BiomeKind.BlossomWoods or
        BiomeKind.Cavern => TerrainAffordance.Heavy,
        _ => TerrainAffordance.Heavy
    };

    /// <summary>
    /// Resolves the minimum terrain affordance required to construct a structure type.
    /// </summary>
    /// <param name="type">The blueprint structure type.</param>
    /// <returns>Minimum affordance rating required.</returns>
    public static TerrainAffordance GetRequiredAffordance(StructureKind type) => type switch
    {
        StructureKind.None => TerrainAffordance.None,
        StructureKind.WoodFloor or StructureKind.StoneFloor => TerrainAffordance.Light,
        StructureKind.WoodWall or StructureKind.WoodDoor or StructureKind.ForgeAnvil or StructureKind.Furnace => TerrainAffordance.Medium,
        StructureKind.StoneWall or StructureKind.StoneDoor or StructureKind.RoofPillar => TerrainAffordance.Heavy,
        StructureKind.MetalWall or StructureKind.MetalDoor => TerrainAffordance.Heavy,
        StructureKind.Campfire => TerrainAffordance.Light,
        StructureKind.Workbench or StructureKind.Stove or StructureKind.WoodChest or StructureKind.WoodBed => TerrainAffordance.Medium,
        StructureKind.WoodTable or StructureKind.WoodShelf or StructureKind.MarketStall => TerrainAffordance.Medium,
        StructureKind.PlankDeck => TerrainAffordance.Light,
        StructureKind.SandstoneWall => TerrainAffordance.Medium,
        StructureKind.WoodBridge => TerrainAffordance.None,
        StructureKind.WoodFence or StructureKind.Barricade or StructureKind.SpikeTrap => TerrainAffordance.Medium,
        StructureKind.AirshipBalloon or StructureKind.CaveEntrance or StructureKind.CaveExit => TerrainAffordance.Light,
        StructureKind.StandingTorch or StructureKind.WallTorch or StructureKind.CookingPot or StructureKind.CryptChest or StructureKind.BountyBoard or StructureKind.Mailbox => TerrainAffordance.Light,
        StructureKind.Waystone or StructureKind.AlchemyBench or StructureKind.GuardPost => TerrainAffordance.Medium,
        StructureKind.RugSmall or StructureKind.RugLarge or StructureKind.Chair or StructureKind.Bench or
            StructureKind.Painting or StructureKind.Banner or StructureKind.PottedPlant or StructureKind.FlowerVase or
            StructureKind.Fireplace or StructureKind.Chandelier or StructureKind.WeaponRack or StructureKind.FishTank => TerrainAffordance.Light,
        StructureKind.FarmPlot => TerrainAffordance.Light,
        StructureKind.PeachBlossom or StructureKind.KumquatTree or StructureKind.BronzeDrum or StructureKind.StarLantern or
            StructureKind.LionHead or StructureKind.JackOLantern or StructureKind.ChristmasTree or StructureKind.Snowman => TerrainAffordance.Light,
        _ => TerrainAffordance.Heavy
    };

    /// <summary>Gets whether a farm plot can be dug in this ground (ADR-103 D1).</summary>
    public static bool IsFarmland(BiomeKind biome) =>
        biome is BiomeKind.LushPlains or BiomeKind.AncientForest or BiomeKind.Savanna or
            BiomeKind.BlossomWoods or BiomeKind.TropicalJungle or BiomeKind.MistySwamp;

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
        StructureKind type,
        bool hasSolidNaturalObstacle,
        bool hasExistingStructure) =>
        ValidatePlacement(affordance, GetRequiredAffordance(type), hasSolidNaturalObstacle, hasExistingStructure);

    /// <summary>
    /// Evaluates whether a structure blueprint with <paramref name="requiredAffordance"/> can be placed on a tile.
    /// </summary>
    /// <param name="affordance">The terrain affordance of the tile.</param>
    /// <param name="requiredAffordance">The minimum terrain affordance required by the structure.</param>
    /// <param name="hasSolidNaturalObstacle">Whether a solid natural prop (trunk, ore) occupies this tile.</param>
    /// <param name="hasExistingStructure">Whether another constructed structure already occupies this tile.</param>
    /// <returns>The placement validation status.</returns>
    public static PlacementValidationOutcome ValidatePlacement(
        TerrainAffordance affordance,
        TerrainAffordance requiredAffordance,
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

        if (affordance < requiredAffordance)
        {
            return PlacementValidationOutcome.InsufficientAffordance;
        }

        return PlacementValidationOutcome.Success;
    }

    /// <summary>
    /// Evaluates whether a structure blueprint with <paramref name="requiredAffordance"/> can be placed on <paramref name="ground"/>.
    /// </summary>
    /// <param name="ground">The terrain tile.</param>
    /// <param name="requiredAffordance">The minimum terrain affordance required by the structure.</param>
    /// <param name="hasSolidNaturalObstacle">Whether a solid natural prop (trunk, ore) occupies this tile.</param>
    /// <param name="hasExistingStructure">Whether another constructed structure already occupies this tile.</param>
    /// <returns>The placement validation status.</returns>
    public static PlacementValidationOutcome ValidatePlacement(
        in MapTile ground,
        TerrainAffordance requiredAffordance,
        bool hasSolidNaturalObstacle = false,
        bool hasExistingStructure = false) =>
        ValidatePlacement(GetAffordance(ground.Biome), requiredAffordance, hasSolidNaturalObstacle, hasExistingStructure);
}
