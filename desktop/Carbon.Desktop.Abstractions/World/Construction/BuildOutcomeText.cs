// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Localization;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Farming;

namespace Carbon.Desktop.Abstractions.World.Construction;

/// <summary>
/// Short localized labels for <see cref="BuildOutcomeCode"/>s (<c>build.result.*</c>, ADR-023), shown next to the placement
/// ghost and in toasts. The codes come from the same <see cref="PlacementRule"/> the server enforces.
/// </summary>
public static class BuildOutcomeText
{
    /// <summary>Describes why a piece of this kind cannot be placed: soil pieces ask for soil, not for a floor.</summary>
    public static string DescribeFor(BuildOutcomeCode code, StructureKind type) =>
        code == BuildOutcomeCode.InsufficientAffordance && FarmingRules.IsFarmStructure(type)
            ? GameText.Get("build.result.not_farmland")
            : Describe(code);

    /// <summary>Describes a placement / construction outcome.</summary>
    /// <param name="code">The result code.</param>
    /// <returns>A short localized label (allocation-free).</returns>
    public static string Describe(BuildOutcomeCode code) => code switch
    {
        BuildOutcomeCode.Ok => GameText.Get("build.result.ok"),
        BuildOutcomeCode.UnknownStructure => GameText.Get("build.result.unknown_structure"),
        BuildOutcomeCode.RotationNotAllowed => GameText.Get("build.result.rotation_not_allowed"),
        BuildOutcomeCode.BlockedByWater => GameText.Get("build.result.blocked_by_water"),
        BuildOutcomeCode.BlockedByCliff => GameText.Get("build.result.blocked_by_cliff"),
        BuildOutcomeCode.InsufficientAffordance => GameText.Get("build.result.insufficient_affordance"),
        BuildOutcomeCode.BlockedByNaturalObstacle => GameText.Get("build.result.blocked_by_natural_obstacle"),
        BuildOutcomeCode.BlockedByExistingStructure => GameText.Get("build.result.blocked_by_existing_structure"),
        BuildOutcomeCode.BlockedByConstructionSite => GameText.Get("build.result.blocked_by_construction_site"),
        BuildOutcomeCode.BlockedByEntity => GameText.Get("build.result.blocked_by_entity"),
        BuildOutcomeCode.RequiresFloor => GameText.Get("build.result.requires_floor"),
        BuildOutcomeCode.RequiresWallsOnSides => GameText.Get("build.result.requires_walls_on_sides"),
        BuildOutcomeCode.OutOfReach => GameText.Get("build.result.out_of_reach"),
        BuildOutcomeCode.PermissionDenied => GameText.Get("build.result.permission_denied"),
        BuildOutcomeCode.NotFound => GameText.Get("build.result.not_found"),
        BuildOutcomeCode.InsufficientMaterials => GameText.Get("build.result.insufficient_materials"),
        BuildOutcomeCode.MaterialsNotDelivered => GameText.Get("build.result.materials_not_delivered"),
        BuildOutcomeCode.ToolTierTooLow => GameText.Get("build.result.tool_tier_too_low"),
        BuildOutcomeCode.InvalidArgument => GameText.Get("build.result.invalid_argument"),
        BuildOutcomeCode.ProtectedSettlement => GameText.Get("build.result.protected_settlement"),
        _ => GameText.Get("build.result.failed"),
    };
}
