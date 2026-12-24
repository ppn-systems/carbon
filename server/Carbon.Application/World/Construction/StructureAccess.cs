// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;

namespace Carbon.Application.World.Construction;

/// <summary>Who may use what stands in a home: the one rule of storage chests and furnaces (ADR-072 D5).</summary>
internal static class StructureAccess
{
    /// <summary>
    /// Whether <paramref name="actorId"/> may open the structure on the tile: its owner and whoever may build for the
    /// owner; anybody when it has no owner or belongs to a faction (a village).
    /// </summary>
    public static bool MayUse(ConstructionLedger ledger, IBuildPermissions permissions, ulong actorId, int tileX, int tileY) =>
        !ledger.TryGetRecord(tileX, tileY, out StructureRecord record) ||
        record.OwnerId == 0UL ||
        StructureOwners.IsFaction(record.OwnerId) ||
        permissions.CanModify(actorId, record.OwnerId);
}
