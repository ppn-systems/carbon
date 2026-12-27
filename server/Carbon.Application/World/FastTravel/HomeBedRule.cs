// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;

namespace Carbon.Application.World.FastTravel;

/// <summary>
/// Which bed may be a player's home (ADR-139): an intact one they built, or one of a player who trusts them with their
/// house. A bed nobody built is nobody's home. Call under the world lock.
/// </summary>
internal sealed class HomeBedRule(BuildingGrid buildings, RecordBook records, IBuildPermissions permissions)
{
    /// <summary>
    /// Gets whether the bed on the tile may be the home of <paramref name="ownerId"/>, and answers the tile the bed is
    /// anchored on, which is the one that is saved.
    /// </summary>
    public bool TryResolve(ulong ownerId, int tileX, int tileY, out int anchorX, out int anchorY)
    {
        anchorX = 0;
        anchorY = 0;
        if (!buildings.TryGetStructure(tileX, tileY, out StructureTile tile) ||
            tile.Type != StructureKind.WoodBed ||
            tile.IsDestroyed ||
            !records.TryGetRecord(tileX, tileY, out StructureRecord record) ||
            record.OwnerId == 0UL ||
            !permissions.CanModify(ownerId, record.OwnerId))
        {
            return false;
        }

        anchorX = tileX - record.AnchorOffsetX;
        anchorY = tileY - record.AnchorOffsetY;
        return true;
    }
}
