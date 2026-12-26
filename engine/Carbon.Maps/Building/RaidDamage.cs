// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Defence;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;

namespace Carbon.Maps.Building;

/// <summary>
/// What an attack does to completed pieces: damage, the ruin of one that fell and raising it again. Not thread-safe:
/// call under the world lock.
/// </summary>
public sealed class RaidDamage
{
    private readonly BuildingGrid _grid;
    private readonly ConstructionLedger _ledger;
    private readonly StructureCatalog _catalog;
    private readonly StructureRights _rights;
    private readonly PlacedPieces _pieces;

    internal RaidDamage(
        BuildingGrid grid,
        ConstructionLedger ledger,
        StructureCatalog catalog,
        StructureRights rights,
        PlacedPieces pieces)
    {
        _grid = grid;
        _ledger = ledger;
        _catalog = catalog;
        _rights = rights;
        _pieces = pieces;
    }

    /// <summary>
    /// Damages every tile of a completed structure (monster attacks, explosions, spikes). When it is destroyed the footprint
    /// is removed, a covered floor is restored and <see cref="BuildingRules.DestroyedDropFraction"/> of each material
    /// is dropped into <paramref name="dropSink"/>.
    /// </summary>
    /// <param name="worldTileX">Any footprint tile X.</param>
    /// <param name="worldTileY">Any footprint tile Y.</param>
    /// <param name="damage">Damage amount (positive).</param>
    /// <param name="dropSink">Optional receiver of dropped materials (ground loot).</param>
    /// <returns>The result; <see cref="BuildMutationOutcome.Progress"/> is the remaining hit point fraction.</returns>
    public BuildMutationOutcome ApplyDamage(int worldTileX, int worldTileY, float damage, IMaterialSink? dropSink)
    {
        if (!(damage > 0f))
        {
            return BuildMutationOutcome.Fail(BuildOutcomeCode.InvalidArgument);
        }

        if (!_rights.TryResolve(worldTileX, worldTileY, out ResolvedStructure resolved))
        {
            return BuildMutationOutcome.Fail(BuildOutcomeCode.NotFound);
        }

        StructureTile anchorTile = StructureTile.Empty;
        foreach ((int x, int y) in resolved.Footprint)
        {
            if (_grid.ApplyDamage(x, y, damage, out StructureTile updated) && resolved.IsAnchor(x, y))
            {
                anchorTile = updated;
            }
        }

        if (!anchorTile.IsDestroyed)
        {
            float remaining = anchorTile.MaxDurability > 0f ? anchorTile.CurrentDurability / anchorTile.MaxDurability : 0f;
            return resolved.Outcome(BuildOutcomeCode.Ok, ConstructionStage.Complete, remaining);
        }

        _pieces.Remove(in resolved);
        if (dropSink is not null && resolved.Definition is not null)
        {
            PlacedPieces.Refund(resolved.Definition, dropSink, _catalog.Rules.DestroyedDropFraction);
        }

        return resolved.Outcome(BuildOutcomeCode.Ok, ConstructionStage.Removed, 0f);
    }

    /// <summary>
    /// Describes the completed structure covering a tile, so it can be built again after a base defence battle
    /// (ADR-096 D4). Furnace contents are left empty for the caller to fill.
    /// </summary>
    /// <param name="worldTileX">Any footprint tile X.</param>
    /// <param name="worldTileY">Any footprint tile Y.</param>
    /// <param name="anchorX">Anchor tile X.</param>
    /// <param name="anchorY">Anchor tile Y.</param>
    /// <param name="ruin">The description.</param>
    /// <returns><see langword="true"/> when a defined structure covers the tile.</returns>
    public bool TryCaptureRuin(int worldTileX, int worldTileY, out int anchorX, out int anchorY, out DefenceRuin? ruin)
    {
        ruin = null;
        anchorX = worldTileX;
        anchorY = worldTileY;
        if (!_rights.TryResolve(worldTileX, worldTileY, out ResolvedStructure resolved) || resolved.Definition is null)
        {
            return false;
        }

        anchorX = resolved.Footprint.AnchorX;
        anchorY = resolved.Footprint.AnchorY;
        CoveredFloor[] floors = new CoveredFloor[resolved.Footprint.Width * resolved.Footprint.Height];
        int at = 0;
        foreach ((int x, int y) in resolved.Footprint)
        {
            floors[at++] = _ledger.TryGetRecord(x, y, out StructureRecord below)
                ? new CoveredFloor(below.FloorBeneath, below.FloorOwnerId)
                : default;
        }

        ruin = new DefenceRuin(resolved.Definition.Type, resolved.Record.Rotation, resolved.Record.OwnerId, resolved.Footprint, floors, default);
        return true;
    }

    /// <summary>
    /// Builds a broken structure again at a share of its durability, with its owner, rotation and floor beneath. Refused
    /// while anything but a floor stands on its footprint.
    /// </summary>
    /// <param name="ruin">The broken structure.</param>
    /// <param name="durabilityFraction">Share of maximum durability, in (0, 1].</param>
    /// <returns><see langword="true"/> when it stands again.</returns>
    public bool TryRestoreRuin(DefenceRuin ruin, float durabilityFraction)
    {
        ArgumentNullException.ThrowIfNull(ruin);
        if (!_catalog.TryGet(ruin.Type, out StructureDefinition definition))
        {
            return false;
        }

        foreach ((int x, int y) in ruin.Footprint)
        {
            if (_grid.TryGetStructure(x, y, out StructureTile standing) &&
                standing.IsOccupied && standing.Category != StructureCategory.Floor)
            {
                return false;
            }
        }

        StructureTile tile = definition.CreateTile();
        tile = tile.ApplyDamage(tile.MaxDurability * (1f - durabilityFraction));
        int at = 0;
        foreach ((int x, int y) in ruin.Footprint)
        {
            CoveredFloor floor = ruin.Floors[at++];
            _pieces.Put(x, y, in tile, new StructureRecord(ruin.OwnerId, (byte)(x - ruin.Footprint.AnchorX), (byte)(y - ruin.Footprint.AnchorY), ruin.Rotation, floor.Type, floor.OwnerId));
        }

        return true;
    }
}
