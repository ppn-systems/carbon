// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Farming;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;

namespace Carbon.Maps.Building;

/// <summary>
/// Whether a piece may be placed: the one rule the server enforces and the client previews with. Reading only; the
/// server calls it under the world lock.
/// </summary>
public sealed class PlacementRule
{
    private readonly BuildingGrid _grid;
    private readonly ConstructionLedger _ledger;
    private readonly StructureCatalog _catalog;
    private readonly IConstructionEnvironment _environment;
    private readonly BuildAuthority _authority;

    internal PlacementRule(
        BuildingGrid grid,
        ConstructionLedger ledger,
        StructureCatalog catalog,
        IConstructionEnvironment environment,
        BuildAuthority authority)
    {
        _grid = grid;
        _ledger = ledger;
        _catalog = catalog;
        _environment = environment;
        _authority = authority;
    }

    /// <summary>Creates the rule over a streamed world, for who only asks and never builds.</summary>
    /// <param name="world">The chunk world.</param>
    /// <param name="catalog">Structure definitions and rules.</param>
    /// <param name="permissions">Ownership policy.</param>
    /// <param name="isEntityAt">Optional predicate reporting live entities on a tile.</param>
    /// <returns>The rule.</returns>
    public static PlacementRule ForWorld(
        ChunkWorld2D world,
        StructureCatalog catalog,
        IBuildPermissions permissions,
        Func<int, int, bool>? isEntityAt = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(permissions);
        return new PlacementRule(
            world.Buildings,
            world.Construction,
            catalog,
            new ChunkConstructionEnvironment(world, isEntityAt),
            new BuildAuthority(world.Buildings, world.Construction, permissions));
    }

    /// <summary>Judges a placement without changing anything.</summary>
    /// <param name="worldTileX">Anchor (top-left) world tile X.</param>
    /// <param name="worldTileY">Anchor (top-left) world tile Y.</param>
    /// <param name="type">Structure type.</param>
    /// <param name="rotation">Placement rotation.</param>
    /// <returns><see cref="BuildOutcomeCode.Ok"/> or the first violated rule.</returns>
    public BuildOutcomeCode Validate(int worldTileX, int worldTileY, StructureKind type, StructureRotation rotation) =>
        this.Validate(worldTileX, worldTileY, type, rotation, actor: null, out _);

    internal StructureRotation AdjustDoorRotation(int worldTileX, int worldTileY, StructureKind type, StructureRotation rotation)
    {
        if (_catalog.TryGet(type, out StructureDefinition doorDef) && doorDef.Category == StructureCategory.Door)
        {
            bool hasNS = this.IsWallLike(worldTileX, worldTileY - 1) && this.IsWallLike(worldTileX, worldTileY + 1);
            bool hasEW = this.IsWallLike(worldTileX - 1, worldTileY) && this.IsWallLike(worldTileX + 1, worldTileY);
            if (hasNS && !hasEW && rotation is StructureRotation.North or StructureRotation.South)
            {
                return StructureRotation.East;
            }

            if (hasEW && !hasNS && rotation is StructureRotation.East or StructureRotation.West)
            {
                return StructureRotation.North;
            }
        }

        return rotation;
    }

    internal BuildOutcomeCode Validate(
        int worldTileX,
        int worldTileY,
        StructureKind type,
        StructureRotation rotation,
        BuildActor? actor,
        out bool isReplacement)
    {
        isReplacement = false;
        if (!_catalog.TryGet(type, out StructureDefinition definition))
        {
            return BuildOutcomeCode.UnknownStructure;
        }

        if (!definition.Buildable)
        {
            return BuildOutcomeCode.PermissionDenied;
        }

        if (rotation != StructureRotation.North && !definition.Rotatable)
        {
            return BuildOutcomeCode.RotationNotAllowed;
        }

        (int width, int height) = definition.GetFootprint(rotation);
        byte anchorHeight = _environment.GetTerrain(worldTileX, worldTileY).HeightLevel;
        Footprint footprint = new(worldTileX, worldTileY, width, height);
        foreach ((int x, int y) in footprint)
        {
            BuildOutcomeCode code = this.ValidateTile(definition, x, y, anchorHeight, width, height, actor, out bool tileReplacement);
            if (code != BuildOutcomeCode.Ok)
            {
                return code;
            }

            isReplacement |= tileReplacement;
        }

        if (definition.RequiresWallsOnSides && !this.HasWallsOnOppositeSides(worldTileX, worldTileY, width, height))
        {
            return BuildOutcomeCode.RequiresWallsOnSides;
        }

        return BuildOutcomeCode.Ok;
    }

    internal bool IsAnyEntityInside(in Footprint footprint)
    {
        foreach ((int x, int y) in footprint)
        {
            if (_environment.IsOccupiedByEntity(x, y))
            {
                return true;
            }
        }

        return false;
    }

    internal bool TryResolveSite(
        in BuildActor actor,
        int worldTileX,
        int worldTileY,
        int reach,
        out int anchorX,
        out int anchorY,
        out ConstructionSite site,
        out StructureDefinition definition,
        out BuildMutationOutcome failure)
    {
        definition = null!;
        if (!_ledger.TryGetSiteAt(worldTileX, worldTileY, out anchorX, out anchorY, out site))
        {
            failure = BuildMutationOutcome.Fail(BuildOutcomeCode.NotFound);
            return false;
        }

        if (!_catalog.TryGet(site.Type, out definition))
        {
            failure = BuildMutationOutcome.Fail(BuildOutcomeCode.UnknownStructure);
            return false;
        }

        BuildOutcomeCode right = _authority.Judge(actor, site.OwnerId, site.Footprint);
        if (right != BuildOutcomeCode.Ok)
        {
            failure = new BuildMutationOutcome(right, site.Stage, site.Footprint, 0f);
            return false;
        }

        if (site.Footprint.DistanceTo(actor.TileX, actor.TileY) > reach)
        {
            failure = new BuildMutationOutcome(BuildOutcomeCode.OutOfReach, site.Stage, site.Footprint, 0f);
            return false;
        }

        failure = default;
        return true;
    }

    private BuildOutcomeCode ValidateTile(
        StructureDefinition definition,
        int x,
        int y,
        byte anchorHeight,
        int width,
        int height,
        BuildActor? actor,
        out bool tileReplacement)
    {
        tileReplacement = false;
        MapTile terrain = _environment.GetTerrain(x, y);
        bool hasBridgeFloor = _grid.Bridges.IsBridge(_grid.TryGetStructure(x, y, out StructureTile top) && !top.IsDestroyed ? top.Type : StructureKind.None) ||
            (_ledger.TryGetRecord(x, y, out StructureRecord below) && _grid.Bridges.IsBridge(below.FloorBeneath));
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

        if (!hasBridgeFloor &&
            !(definition.IsBridge && terrain.Biome == Biomes.BiomeKind.ShallowWater) &&
            affordance < definition.Affordance)
        {
            return BuildOutcomeCode.InsufficientAffordance;
        }

        if (FarmingRules.IsFarmStructure(definition.Type) && !BuildingFoundation.IsFarmland(terrain.Biome))
        {
            return BuildOutcomeCode.InsufficientAffordance;
        }

        if (_ledger.IsReserved(x, y))
        {
            return BuildOutcomeCode.BlockedByConstructionSite;
        }

        if (_authority.IsFactionProtected(x, y))
        {
            return BuildOutcomeCode.ProtectedSettlement;
        }

        bool hasFloor = false;
        if (_grid.TryGetStructure(x, y, out StructureTile existing) && existing.IsOccupied)
        {
            hasFloor = existing.Category == StructureCategory.Floor && !existing.IsDestroyed;
            if (!hasFloor || definition.Category == StructureCategory.Floor)
            {
                if (width == 1 && height == 1 && existing.Type != definition.Type &&
                    this.CanReplaceExisting(definition, existing, x, y, actor, out BuildOutcomeCode denyCode))
                {
                    if (denyCode != BuildOutcomeCode.Ok)
                    {
                        return denyCode;
                    }

                    tileReplacement = true;
                }
                else
                {
                    return BuildOutcomeCode.BlockedByExistingStructure;
                }
            }
        }

        // ADR-136 D4: only who has the right builds on the floor of another.
        if (hasFloor && definition.Category != StructureCategory.Floor && actor is { } builder &&
            _authority.Judge(builder, _authority.FloorOwnerAt(x, y), floorOwnerId: 0UL) is BuildOutcomeCode floorDenied and not BuildOutcomeCode.Ok)
        {
            return floorDenied;
        }

        if (_environment.HasSolidProp(x, y))
        {
            return BuildOutcomeCode.BlockedByNaturalObstacle;
        }

        if (definition.IsSolid && !tileReplacement && _environment.IsOccupiedByEntity(x, y))
        {
            return BuildOutcomeCode.BlockedByEntity;
        }

        if (definition.RequiresFloor && !hasFloor)
        {
            return BuildOutcomeCode.RequiresFloor;
        }

        return BuildOutcomeCode.Ok;
    }

    private bool CanReplaceExisting(
        StructureDefinition incoming,
        in StructureTile existing,
        int x,
        int y,
        BuildActor? actor,
        out BuildOutcomeCode denyCode)
    {
        denyCode = BuildOutcomeCode.Ok;
        bool compatible = (incoming.CanPlaceOverWall && existing.Category == StructureCategory.Wall) ||
            (!string.IsNullOrEmpty(incoming.ReplaceGroup) &&
             _catalog.TryGet(existing.Type, out StructureDefinition existingDef) &&
             string.Equals(incoming.ReplaceGroup, existingDef.ReplaceGroup, StringComparison.Ordinal));
        if (!compatible)
        {
            return false;
        }

        if (actor is { } changer && _ledger.TryGetRecord(x, y, out StructureRecord rec))
        {
            denyCode = _authority.Judge(changer, rec.OwnerId, Footprint.Tile(x, y));
        }

        return true;
    }

    private bool HasWallsOnOppositeSides(int anchorX, int anchorY, int width, int height)
    {
        bool northSouth = true;
        for (int dx = 0; dx < width && northSouth; dx++)
        {
            northSouth = this.IsWallLike(anchorX + dx, anchorY - 1) && this.IsWallLike(anchorX + dx, anchorY + height);
        }

        if (northSouth)
        {
            return true;
        }

        bool eastWest = true;
        for (int dy = 0; dy < height && eastWest; dy++)
        {
            eastWest = this.IsWallLike(anchorX - 1, anchorY + dy) && this.IsWallLike(anchorX + width, anchorY + dy);
        }

        return eastWest;
    }

    private bool IsWallLike(int x, int y)
    {
        if (_grid.TryGetStructure(x, y, out StructureTile structure) && !structure.IsDestroyed)
        {
            return WallAutotiler.CanConnectToWall(structure.Category);
        }

        return _ledger.TryGetSiteAt(x, y, out _, out _, out ConstructionSite site) &&
            _catalog.TryGet(site.Type, out StructureDefinition definition) &&
            WallAutotiler.CanConnectToWall(definition.Category);
    }
}
