// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Structures;

namespace Carbon.Maps.Building;

/// <summary>
/// Puts completed pieces up and takes them away: the one place that writes a tile with its record, gives a covered
/// floor back and works out what a piece gives back. Not thread-safe: call under the world lock.
/// </summary>
internal sealed class PlacedPieces
{
    private readonly BuildingGrid _grid;
    private readonly RecordBook _records;
    private readonly StructureCatalog _catalog;
    private readonly TakeDownWork _takeDown;

    private readonly IConstructionEnvironment _environment;

    public PlacedPieces(
        BuildingGrid grid, RecordBook records, StructureCatalog catalog, TakeDownWork takeDown, IConstructionEnvironment environment)
    {
        _environment = environment;
        _grid = grid;
        _records = records;
        _catalog = catalog;
        _takeDown = takeDown;
    }

    /// <summary>
    /// Gets whether the piece on the tile is what is left of a fallen outpost, nobody's: it gives no material back, so a
    /// freed ruin is no mine (ADR-205 D11). Whatever a player builds there is theirs and gives back as any piece does.
    /// </summary>
    public bool IsSpoil(int tileX, int tileY) =>
        _records.TryGetRecord(tileX, tileY, out StructureRecord record) && record.OwnerId == 0UL && _environment.HasFallen(tileX, tileY);

    /// <summary>Puts one tile of a piece up with its record.</summary>
    public void Put(int tileX, int tileY, in StructureTile tile, in StructureRecord record)
    {
        // Work on taking a piece down is that piece's: another one on the tile starts from nothing.
        _takeDown.Forget(tileX, tileY);
        _grid.PlaceStructure(tileX, tileY, in tile);
        _records.SetRecord(tileX, tileY, record);
    }

    /// <summary>
    /// Puts up the piece a finished site describes. A floor beneath is kept; what the site replaces gives a share back.
    /// </summary>
    public void Raise(ConstructionSite site, StructureDefinition definition, IMaterialSink? replaceRefundSink)
    {
        StructureTile tile = definition.CreateTile();
        foreach ((int tx, int ty) in site.Footprint)
        {
            // ADR-192 D2: a floor finished where a piece stands lies beneath it, and the piece is not touched.
            if (_grid.TryGetStructure(tx, ty, out StructureTile standing) && FloorUnderneath.Covers(definition, standing))
            {
                this.LayBeneath(tx, ty, definition.Type, site.OwnerId, replaceRefundSink);
                continue;
            }

            StructureKind floorBeneath = StructureKind.None;
            ulong floorOwner = 0UL;
            if (site.IsReplacement && _grid.TryGetStructure(tx, ty, out StructureTile replacedTile) && replacedTile.IsOccupied)
            {
                if (definition.Category != StructureCategory.Floor && _records.TryGetRecord(tx, ty, out StructureRecord prevRecord))
                {
                    floorBeneath = prevRecord.FloorBeneath;
                    floorOwner = prevRecord.FloorOwnerId;
                }

                if (replaceRefundSink is not null && !this.IsSpoil(tx, ty) &&
                    _catalog.TryGet(replacedTile.Type, out StructureDefinition oldDefinition))
                {
                    Refund(oldDefinition, replaceRefundSink, _catalog.Rules.DeconstructRefundFraction);
                }
            }
            else if (_grid.TryGetStructure(tx, ty, out StructureTile existing) && existing.Category == StructureCategory.Floor)
            {
                floorBeneath = existing.Type;
                floorOwner = _records.TryGetRecord(tx, ty, out StructureRecord floorRecord) ? floorRecord.OwnerId : 0UL;
            }

            this.Put(tx, ty, in tile, new StructureRecord(site.OwnerId, (byte)(tx - site.Footprint.AnchorX), (byte)(ty - site.Footprint.AnchorY), site.Rotation, floorBeneath, floorOwner));
        }
    }

    // A floor already there gives back what an upgrade gives.
    private void LayBeneath(int tileX, int tileY, StructureKind floor, ulong floorOwner, IMaterialSink? refundSink)
    {
        _ = _records.TryGetRecord(tileX, tileY, out StructureRecord record);
        if (refundSink is not null && _catalog.TryGet(record.FloorBeneath, out StructureDefinition old))
        {
            Refund(old, refundSink, _catalog.Rules.DeconstructRefundFraction);
        }

        _records.SetRecord(tileX, tileY, record with { FloorBeneath = floor, FloorOwnerId = floorOwner });
    }

    /// <summary>Takes a piece away whole, giving each tile its covered floor back.</summary>
    public void Remove(in ResolvedStructure piece)
    {
        _takeDown.Forget(piece.Footprint.AnchorX, piece.Footprint.AnchorY);
        foreach ((int x, int y) in piece.Footprint)
        {
            StructureKind floorBeneath = _records.TryGetRecord(x, y, out StructureRecord record) ? record.FloorBeneath : StructureKind.None;
            _ = _grid.TryDemolishStructure(x, y);
            _records.RemoveRecord(x, y);
            if (floorBeneath != StructureKind.None && _catalog.TryGet(floorBeneath, out StructureDefinition floor))
            {
                StructureTile floorTile = floor.CreateTile();
                this.Put(x, y, in floorTile, new StructureRecord(record.FloorOwnerId, 0, 0, StructureRotation.North, StructureKind.None));
            }
        }
    }

    /// <summary>Gives a share of what a piece cost.</summary>
    public static void Refund(StructureDefinition definition, IMaterialSink sink, float fraction)
    {
        foreach (MaterialCost cost in definition.Cost)
        {
            int quantity = cost.Refund(fraction);
            if (quantity > 0)
            {
                sink.Add(cost.ItemId, quantity);
            }
        }
    }
}
