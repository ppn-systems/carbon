// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Maps.Building.Placement;

/// <summary>
/// Detailed outcome of a <see cref="ConstructionEngine"/> mutation.
/// </summary>
public enum BuildOutcomeCode : byte
{
    /// <summary>The mutation was applied.</summary>
    Ok = 0,

    /// <summary>The structure type has no definition in the catalog.</summary>
    UnknownStructure = 1,

    /// <summary>The definition does not allow the requested rotation.</summary>
    RotationNotAllowed = 2,

    /// <summary>A footprint tile is open water.</summary>
    BlockedByWater = 3,

    /// <summary>A footprint tile is a cliff / solid rock, or the footprint spans different height levels.</summary>
    BlockedByCliff = 4,

    /// <summary>The terrain cannot bear the structure.</summary>
    InsufficientAffordance = 5,

    /// <summary>A solid natural prop (tree, rock) occupies a footprint tile.</summary>
    BlockedByNaturalObstacle = 6,

    /// <summary>A completed structure occupies a footprint tile.</summary>
    BlockedByExistingStructure = 7,

    /// <summary>Another blueprint or frame reserves a footprint tile.</summary>
    BlockedByConstructionSite = 8,

    /// <summary>A live entity stands on a footprint tile of a solid structure.</summary>
    BlockedByEntity = 9,

    /// <summary>The structure needs a completed floor under every footprint tile.</summary>
    RequiresFloor = 10,

    /// <summary>A door must sit between two opposite walls.</summary>
    RequiresWallsOnSides = 11,

    /// <summary>The actor is too far from the footprint.</summary>
    OutOfReach = 12,

    /// <summary>The actor is neither the owner nor allowed by the owner.</summary>
    PermissionDenied = 13,

    /// <summary>No blueprint, frame or structure exists at the location.</summary>
    NotFound = 14,

    /// <summary>The material source has none of the still-missing materials.</summary>
    InsufficientMaterials = 15,

    /// <summary>Construction work requires every material to be delivered first.</summary>
    MaterialsNotDelivered = 16,

    /// <summary>The actor's tool tier is below the structure's required tier.</summary>
    ToolTierTooLow = 17,

    /// <summary>The argument is invalid (non-positive work or damage, type None).</summary>
    InvalidArgument = 18,

    /// <summary>The tile belongs to a settlement faction (a generated village) that players may not build on or modify.</summary>
    ProtectedSettlement = 19
}
