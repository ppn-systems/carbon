// Copyright (c) 2026 PPN Systems. All rights reserved.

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
    private readonly ConstructionLedger _ledger;
    private readonly StructureCatalog _catalog;
    private readonly TakeDownWork _takeDown;

    public PlacedPieces(BuildingGrid grid, ConstructionLedger ledger, StructureCatalog catalog, TakeDownWork takeDown)
    {
        _grid = grid;
        _ledger = ledger;
        _catalog = catalog;
        _takeDown = takeDown;
    }

    /// <summary>Puts one tile of a piece up with its record.</summary>
    public void Put(int tileX, int tileY, in StructureTile tile, in StructureRecord record)
    {
        _grid.PlaceStructure(tileX, tileY, in tile);
        _ledger.SetRecord(tileX, tileY, record);
    }

    /// <summary>Takes a piece away whole, giving each tile its covered floor back.</summary>
    public void Remove(in ResolvedStructure piece)
    {
        _takeDown.Forget(piece.Footprint.AnchorX, piece.Footprint.AnchorY);
        foreach ((int x, int y) in piece.Footprint)
        {
            StructureKind floorBeneath = _ledger.TryGetRecord(x, y, out StructureRecord record) ? record.FloorBeneath : StructureKind.None;
            _ = _grid.TryDemolishStructure(x, y);
            _ledger.RemoveRecord(x, y);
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
