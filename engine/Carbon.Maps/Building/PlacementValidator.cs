// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Farming;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;

namespace Carbon.Maps.Building;

/// <summary>
/// Placement validation, footprint resolution, reach checks, and wall-continuity queries for <see cref="ConstructionEngine"/>.
/// </summary>
internal sealed class PlacementValidator
{
    private readonly BuildingGrid _grid;
    private readonly ConstructionLedger _ledger;
    private readonly StructureCatalog _catalog;
    private readonly IConstructionEnvironment _environment;
    private readonly IBuildPermissions _permissions;

    public PlacementValidator(
        BuildingGrid grid,
        ConstructionLedger ledger,
        StructureCatalog catalog,
        IConstructionEnvironment environment,
        IBuildPermissions permissions)
    {
        _grid = grid;
        _ledger = ledger;
        _catalog = catalog;
        _environment = environment;
        _permissions = permissions;
    }

    public StructureRotation AdjustDoorRotation(int worldTileX, int worldTileY, StructureKind type, StructureRotation rotation)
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

    public BuildOutcomeCode ValidatePlacement(
        int worldTileX,
        int worldTileY,
        StructureKind type,
        StructureRotation rotation,
        ulong? actorId,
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
        for (int dy = 0; dy < height; dy++)
        {
            for (int dx = 0; dx < width; dx++)
            {
                BuildOutcomeCode code = this.ValidateTile(definition, worldTileX + dx, worldTileY + dy, anchorHeight, width, height, actorId, out bool tileReplacement);
                if (code != BuildOutcomeCode.Ok)
                {
                    return code;
                }

                isReplacement |= tileReplacement;
            }
        }

        if (definition.RequiresWallsOnSides && !this.HasWallsOnOppositeSides(worldTileX, worldTileY, width, height))
        {
            return BuildOutcomeCode.RequiresWallsOnSides;
        }

        return BuildOutcomeCode.Ok;
    }

    public bool IsFactionProtected(int worldTileX, int worldTileY) =>
        _ledger.TryGetRecord(worldTileX, worldTileY, out StructureRecord record) && StructureOwners.IsFaction(record.OwnerId);

    public bool IsAnyEntityInside(int anchorX, int anchorY, int width, int height)
    {
        for (int dy = 0; dy < height; dy++)
        {
            for (int dx = 0; dx < width; dx++)
            {
                if (_environment.IsOccupiedByEntity(anchorX + dx, anchorY + dy))
                {
                    return true;
                }
            }
        }

        return false;
    }

    public bool TryResolveSite(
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

        if (!_permissions.CanModify(actor.ActorId, site.OwnerId))
        {
            failure = new BuildMutationOutcome(BuildOutcomeCode.PermissionDenied, site.Stage, anchorX, anchorY, site.Width, site.Height, 0f);
            return false;
        }

        if (!IsWithinReach(actor, anchorX, anchorY, site.Width, site.Height, reach))
        {
            failure = new BuildMutationOutcome(BuildOutcomeCode.OutOfReach, site.Stage, anchorX, anchorY, site.Width, site.Height, 0f);
            return false;
        }

        failure = default;
        return true;
    }

    public bool TryResolveStructure(int worldTileX, int worldTileY, out ResolvedStructure resolved)
    {
        resolved = default;
        if (!_grid.TryGetStructure(worldTileX, worldTileY, out StructureTile tile) || !tile.IsOccupied)
        {
            return false;
        }

        // Structures without a record (world-generated) are unowned single tiles.
        bool hasRecord = _ledger.TryGetRecord(worldTileX, worldTileY, out StructureRecord record);
        StructureDefinition? definition = _catalog.TryGet(tile.Type, out StructureDefinition def) ? def : null;
        (int width, int height) = definition is not null && hasRecord ? definition.GetFootprint(record.Rotation) : (1, 1);
        resolved = new ResolvedStructure(worldTileX - record.AnchorOffsetX, worldTileY - record.AnchorOffsetY, width, height, record, definition);
        return true;
    }

    public static bool IsWithinReach(in BuildActor actor, int anchorX, int anchorY, int width, int height, int reach)
    {
        int dx = Math.Max(Math.Max(anchorX - actor.TileX, actor.TileX - (anchorX + width - 1)), 0);
        int dy = Math.Max(Math.Max(anchorY - actor.TileY, actor.TileY - (anchorY + height - 1)), 0);
        return Math.Max(dx, dy) <= reach;
    }

    private BuildOutcomeCode ValidateTile(
        StructureDefinition definition,
        int x,
        int y,
        byte anchorHeight,
        int width,
        int height,
        ulong? actorId,
        out bool tileReplacement)
    {
        tileReplacement = false;
        MapTile terrain = _environment.GetTerrain(x, y);
        bool hasBridgeFloor = _grid.TryGetStructure(x, y, out StructureTile bridgeCandidate) &&
            bridgeCandidate.IsOccupied &&
            !bridgeCandidate.IsDestroyed &&
            _catalog.TryGet(bridgeCandidate.Type, out StructureDefinition bridgeDef) &&
            bridgeDef.IsBridge;
        TerrainAffordance affordance = BuildingFoundation.GetAffordance(terrain.Biome);
        if (affordance == TerrainAffordance.None &&
            !hasBridgeFloor &&
            !(definition.IsBridge && terrain.Biome == Biomes.BiomeKind.ShallowWater))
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

        if ((definition.Type == StructureKind.FarmPlot || FarmingRules.IsSprinkler(definition.Type)) && !BuildingFoundation.IsFarmland(terrain.Biome))
        {
            return BuildOutcomeCode.InsufficientAffordance;
        }

        if (_ledger.IsReserved(x, y))
        {
            return BuildOutcomeCode.BlockedByConstructionSite;
        }

        if (this.IsFactionProtected(x, y))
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
                    this.CanReplaceExisting(definition, existing, x, y, actorId, out BuildOutcomeCode denyCode))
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
        ulong? actorId,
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

        if (actorId is ulong actor && _ledger.TryGetRecord(x, y, out StructureRecord rec) && !_permissions.CanModify(actor, rec.OwnerId))
        {
            denyCode = BuildOutcomeCode.PermissionDenied;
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
