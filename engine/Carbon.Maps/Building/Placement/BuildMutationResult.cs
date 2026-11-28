// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;
using Carbon.Maps.Building.Construction;

namespace Carbon.Maps.Building.Placement;

/// <summary>
/// Result of a <see cref="BuildingService"/> mutation, carrying the reason code and the affected footprint so the
/// server can mark dirty chunks and broadcast pushes.
/// </summary>
/// <param name="Code">Detailed outcome.</param>
/// <param name="Stage">Stage of the site/structure after the mutation.</param>
/// <param name="AnchorX">Anchor world tile X of the footprint.</param>
/// <param name="AnchorY">Anchor world tile Y of the footprint.</param>
/// <param name="Width">Footprint width in tiles (0 when nothing was resolved).</param>
/// <param name="Height">Footprint height in tiles (0 when nothing was resolved).</param>
/// <param name="Progress">Work progress in [0, 1] for construction or deconstruction.</param>
public readonly record struct BuildMutationResult(
    BuildResultCode Code,
    ConstructionStage Stage,
    int AnchorX,
    int AnchorY,
    int Width,
    int Height,
    float Progress)
{
    /// <summary>Gets a value indicating whether the mutation was applied.</summary>
    public bool IsSuccess => this.Code == BuildResultCode.Ok;

    /// <summary>Creates a failed result without footprint information.</summary>
    /// <param name="code">Failure code.</param>
    /// <returns>The result.</returns>
    public static BuildMutationResult Fail(BuildResultCode code) => new(code, ConstructionStage.None, 0, 0, 0, 0, 0f);

    /// <summary>Maps the detailed code onto the wire-level <see cref="OpStatus"/> used by <see cref="MutationResult"/>.</summary>
    /// <returns>The wire status.</returns>
    public OpStatus ToOpStatus() => this.Code switch
    {
        BuildResultCode.Ok => OpStatus.Ok,
        BuildResultCode.PermissionDenied => OpStatus.Forbidden,
        BuildResultCode.ProtectedSettlement => OpStatus.Forbidden,
        BuildResultCode.NotFound => OpStatus.NotFound,
        BuildResultCode.OutOfReach => OpStatus.OutOfRange,
        BuildResultCode.BlockedByNaturalObstacle or
        BuildResultCode.BlockedByExistingStructure or
        BuildResultCode.BlockedByConstructionSite or
        BuildResultCode.BlockedByEntity or
        BuildResultCode.InsufficientMaterials or
        BuildResultCode.MaterialsNotDelivered => OpStatus.Conflict,
        BuildResultCode.UnknownStructure or
        BuildResultCode.RotationNotAllowed or
        BuildResultCode.BlockedByWater or
        BuildResultCode.BlockedByCliff or
        BuildResultCode.InsufficientAffordance or
        BuildResultCode.RequiresFloor or
        BuildResultCode.RequiresWallsOnSides or
        BuildResultCode.ToolTierTooLow or
        BuildResultCode.InvalidArgument => OpStatus.Invalid,
        _ => OpStatus.Invalid
    };
}
