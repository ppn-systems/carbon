// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;

namespace Carbon.Maps.Building;

/// <summary>
/// Resolved footprint anchor, dimensions, ownership record, and catalog definition of a placed structure.
/// </summary>
internal readonly record struct ResolvedStructure(
    Footprint Footprint,
    StructureRecord Record,
    StructureDefinition? Definition)
{
    public bool IsAnchor(int tileX, int tileY) => tileX == this.Footprint.AnchorX && tileY == this.Footprint.AnchorY;

    public BuildMutationOutcome Outcome(BuildOutcomeCode code, ConstructionStage stage, float progress) =>
        new(code, stage, this.Footprint, progress);
}
