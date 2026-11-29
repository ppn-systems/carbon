// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;
using Carbon.Maps.Building.Construction;

namespace Carbon.Maps.Building.Placement;

/// <summary>
/// Result of a <see cref="ConstructionEngine"/> mutation, carrying the reason code and the affected footprint so the
/// server can mark dirty chunks and broadcast pushes.
/// </summary>
/// <param name="Code">Detailed outcome.</param>
/// <param name="Stage">Stage of the site/structure after the mutation.</param>
/// <param name="AnchorX">Anchor world tile X of the footprint.</param>
/// <param name="AnchorY">Anchor world tile Y of the footprint.</param>
/// <param name="Width">Footprint width in tiles (0 when nothing was resolved).</param>
/// <param name="Height">Footprint height in tiles (0 when nothing was resolved).</param>
/// <param name="Progress">Work progress in [0, 1] for construction or deconstruction.</param>
public readonly record struct BuildMutationOutcome(
    BuildOutcomeCode Code,
    ConstructionStage Stage,
    int AnchorX,
    int AnchorY,
    int Width,
    int Height,
    float Progress)
{
    /// <summary>Gets a value indicating whether the mutation was applied.</summary>
    public bool IsSuccess => this.Code == BuildOutcomeCode.Ok;

    /// <summary>Creates a failed result without footprint information.</summary>
    /// <param name="code">Failure code.</param>
    /// <returns>The result.</returns>
    public static BuildMutationOutcome Fail(BuildOutcomeCode code) => new(code, ConstructionStage.None, 0, 0, 0, 0, 0f);

    /// <summary>Maps the detailed code onto the wire-level <see cref="OpStatus"/> used by <see cref="MutationResult"/>.</summary>
    /// <returns>The wire status.</returns>
    public OpStatus ToOpStatus() => this.Code switch
    {
        BuildOutcomeCode.Ok => OpStatus.Ok,
        BuildOutcomeCode.PermissionDenied => OpStatus.Forbidden,
        BuildOutcomeCode.ProtectedSettlement => OpStatus.Forbidden,
        BuildOutcomeCode.NotFound => OpStatus.NotFound,
        BuildOutcomeCode.OutOfReach => OpStatus.OutOfRange,
        BuildOutcomeCode.BlockedByNaturalObstacle or
        BuildOutcomeCode.BlockedByExistingStructure or
        BuildOutcomeCode.BlockedByConstructionSite or
        BuildOutcomeCode.BlockedByEntity or
        BuildOutcomeCode.InsufficientMaterials or
        BuildOutcomeCode.MaterialsNotDelivered => OpStatus.Conflict,
        BuildOutcomeCode.UnknownStructure or
        BuildOutcomeCode.RotationNotAllowed or
        BuildOutcomeCode.BlockedByWater or
        BuildOutcomeCode.BlockedByCliff or
        BuildOutcomeCode.InsufficientAffordance or
        BuildOutcomeCode.RequiresFloor or
        BuildOutcomeCode.RequiresWallsOnSides or
        BuildOutcomeCode.ToolTierTooLow or
        BuildOutcomeCode.InvalidArgument => OpStatus.Invalid,
        _ => OpStatus.Invalid
    };
}
