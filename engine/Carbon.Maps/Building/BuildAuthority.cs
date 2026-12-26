// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;

namespace Carbon.Maps.Building;

/// <summary>
/// The one answer to who may change a piece or a construction site (ADR-136 D1): a blow, taking down, repairing, packing
/// up, replacing, cancelling a site and the no-roof mark all ask it. Changes nothing.
/// </summary>
public sealed class BuildAuthority
{
    private readonly BuildingGrid _grid;
    private readonly ConstructionLedger _ledger;
    private readonly IBuildPermissions _permissions;

    /// <summary>Initializes a new instance of the <see cref="BuildAuthority"/> class.</summary>
    /// <param name="grid">Grid of completed structures.</param>
    /// <param name="ledger">Store of ownership records.</param>
    /// <param name="permissions">Who trusts whom.</param>
    public BuildAuthority(BuildingGrid grid, ConstructionLedger ledger, IBuildPermissions permissions)
    {
        _grid = grid ?? throw new ArgumentNullException(nameof(grid));
        _ledger = ledger ?? throw new ArgumentNullException(nameof(ledger));
        _permissions = permissions ?? throw new ArgumentNullException(nameof(permissions));
    }

    /// <summary>
    /// Judges a change to what <paramref name="ownerId"/> owns standing on the floor of <paramref name="floorOwnerId"/>.
    /// In this order: a faction's piece only the faction; nobody's piece everybody; else the owner and those they trust,
    /// the owner of the floor (not that owner's guests), and an operator in creative mode.
    /// </summary>
    /// <param name="actor">Server-resolved acting player.</param>
    /// <param name="ownerId">Owner of the piece (0 = nobody).</param>
    /// <param name="floorOwnerId">Owner of the floor it stands on (0 = no floor, or nobody's).</param>
    /// <returns><see cref="BuildOutcomeCode.Ok"/>, <see cref="BuildOutcomeCode.ProtectedSettlement"/> or <see cref="BuildOutcomeCode.PermissionDenied"/>.</returns>
    public BuildOutcomeCode Judge(in BuildActor actor, ulong ownerId, ulong floorOwnerId)
    {
        if (StructureOwners.IsFaction(ownerId))
        {
            return actor.ActorId == ownerId ? BuildOutcomeCode.Ok : BuildOutcomeCode.ProtectedSettlement;
        }

        return ownerId == 0UL ||
            actor.ActorId == floorOwnerId ||
            actor.IsOperator ||
            _permissions.CanModify(actor.ActorId, ownerId)
                ? BuildOutcomeCode.Ok
                : BuildOutcomeCode.PermissionDenied;
    }

    /// <summary>
    /// Judges a change to what <paramref name="ownerId"/> owns on a footprint: whoever owns a floor under any of its tiles
    /// counts as the owner of the floor it stands on.
    /// </summary>
    /// <param name="actor">Server-resolved acting player.</param>
    /// <param name="ownerId">Owner of the piece or site (0 = nobody).</param>
    /// <param name="footprint">The tiles of the piece or site.</param>
    /// <returns>As <see cref="Judge(in BuildActor, ulong, ulong)"/>.</returns>
    public BuildOutcomeCode Judge(in BuildActor actor, ulong ownerId, in Footprint footprint)
    {
        BuildOutcomeCode code = BuildOutcomeCode.PermissionDenied;
        foreach ((int x, int y) in footprint)
        {
            code = this.Judge(actor, ownerId, this.FloorOwnerAt(x, y));
            if (code != BuildOutcomeCode.PermissionDenied)
            {
                break;
            }
        }

        return code;
    }

    /// <summary>Gets whether the tile carries a structure owned by a world faction (a generated village).</summary>
    public bool IsFactionProtected(int tileX, int tileY) =>
        _ledger.TryGetRecord(tileX, tileY, out StructureRecord record) && StructureOwners.IsFaction(record.OwnerId);

    /// <summary>Gets the owner of the floor on a tile, seen or covered by a piece (0 = no floor, or nobody's).</summary>
    /// <param name="worldTileX">World tile X.</param>
    /// <param name="worldTileY">World tile Y.</param>
    /// <returns>The floor's owner id.</returns>
    public ulong FloorOwnerAt(int worldTileX, int worldTileY)
    {
        if (!_ledger.TryGetRecord(worldTileX, worldTileY, out StructureRecord record))
        {
            return 0UL;
        }

        return _grid.TryGetStructure(worldTileX, worldTileY, out StructureTile tile) && tile.Category == StructureCategory.Floor
            ? record.OwnerId
            : record.FloorOwnerId;
    }
}
