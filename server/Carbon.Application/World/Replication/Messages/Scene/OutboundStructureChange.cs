// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;

namespace Carbon.Application.World.Replication.Messages.Scene;

internal readonly record struct OutboundStructureChange(
    int RecipientsOffset,
    int RecipientsCount,
    int TileX,
    int TileY,
    byte StructureType,
    byte DoorState,
    bool IsDamaged,
    bool NoRoof)
{
    /// <summary>
    /// The state of a tile as the grid has it now. Every push about a tile is made here, so none of them says less about
    /// the tile than another (ADR-136).
    /// </summary>
    public static OutboundStructureChange Of(BuildingGrid grid, int offset, int count, int tileX, int tileY, bool isDamaged = false)
    {
        StructureTile tile = grid.TryGetStructure(tileX, tileY, out StructureTile current) ? current : StructureTile.Empty;
        return new OutboundStructureChange(
            offset, count, tileX, tileY, (byte)tile.Type, (byte)tile.DoorState, isDamaged, grid.Roofs.IsNoRoofAt(tileX, tileY));
    }
}
