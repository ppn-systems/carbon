// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;

namespace Carbon.Maps.Building;

/// <summary>
/// Whether a piece may be placed: the one rule the server enforces and the client previews with. Reading only; the
/// server calls it under the world lock.
/// </summary>
public sealed class PlacementRule
{
    private readonly BuildingGrid _grid;
    private readonly GroundRule _ground;
    private readonly UnderFloorRule _underFloor;
    private readonly SiteBook _sites;
    private readonly RecordBook _records;
    private readonly StructureCatalog _catalog;
    private readonly IConstructionEnvironment _environment;
    private readonly BuildAuthority _authority;

    internal PlacementRule(
        BuildingGrid grid,
        SiteBook sites,
        RecordBook records,
        StructureCatalog catalog,
        IConstructionEnvironment environment,
        BuildAuthority authority)
    {
        _grid = grid;
        _sites = sites;
        _records = records;
        _catalog = catalog;
        _environment = environment;
        _ground = new GroundRule(grid, records, environment);
        _authority = authority;
        _underFloor = new UnderFloorRule(grid, records, catalog, authority);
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
            world.SiteBook,
            world.Records,
            catalog,
            new ChunkConstructionEnvironment(world, isEntityAt),
            new BuildAuthority(world.Buildings, world.Records, permissions));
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

    /// <summary>Judges, at work on a floor frame, whether a piece standing there now lets the actor lay it.</summary>
    internal BuildOutcomeCode JudgeLaying(in BuildActor actor, StructureDefinition definition, int x, int y) =>
        _grid.TryGetStructure(x, y, out StructureTile standing) && FloorUnderneath.Covers(definition, standing)
            ? _underFloor.JudgeRight(actor, x, y)
            : BuildOutcomeCode.Ok;

    /// <summary>
    /// Gets whose a new site is, when not its orderer's (0): a floor under a piece is the floor's owner's where one lies,
    /// else the piece's (ADR-192 D4); a replacement is the owner's of what it replaces (ADR-136 D5).
    /// </summary>
    internal ulong SiteOwner(StructureDefinition definition, int x, int y, bool isReplacement)
    {
        if (_grid.TryGetStructure(x, y, out StructureTile standing) && FloorUnderneath.Covers(definition, standing))
        {
            _ = _records.TryGetRecord(x, y, out StructureRecord under);
            return under.FloorBeneath != StructureKind.None && under.FloorOwnerId != 0UL ? under.FloorOwnerId : under.OwnerId;
        }

        if (!isReplacement)
        {
            return 0UL;
        }

        return definition.Category == StructureCategory.Floor ? _authority.FloorOwnerAt(x, y)
            : _records.TryGetRecord(x, y, out StructureRecord record) ? record.OwnerId
            : 0UL;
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
        BuildOutcomeCode ground = _ground.Judge(definition, x, y, anchorHeight);
        if (ground != BuildOutcomeCode.Ok)
        {
            return ground;
        }

        if (_sites.IsReserved(x, y))
        {
            return BuildOutcomeCode.BlockedByConstructionSite;
        }

        if (_authority.IsFactionProtected(x, y) || _environment.IsKeptClear(x, y))
        {
            return BuildOutcomeCode.ProtectedSettlement;
        }

        bool hasFloor = false;
        if (_grid.TryGetStructure(x, y, out StructureTile existing) && existing.IsOccupied)
        {
            if (FloorUnderneath.Covers(definition, existing))
            {
                return _underFloor.Judge(definition, x, y, actor, out tileReplacement);
            }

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

        if (actor is { } changer && _records.TryGetRecord(x, y, out StructureRecord rec))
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

        return _sites.TryGetSiteAt(x, y, out _, out _, out ConstructionSite site) &&
            _catalog.TryGet(site.Type, out StructureDefinition definition) &&
            WallAutotiler.CanConnectToWall(definition.Category);
    }
}
