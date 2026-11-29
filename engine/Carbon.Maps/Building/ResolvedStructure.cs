// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;

namespace Carbon.Maps.Building;

/// <summary>
/// Resolved footprint anchor, dimensions, ownership record, and catalog definition of a placed structure.
/// </summary>
internal readonly record struct ResolvedStructure(
    int AnchorX,
    int AnchorY,
    int Width,
    int Height,
    StructureRecord Record,
    StructureDefinition? Definition)
{
    public BuildMutationOutcome Outcome(BuildOutcomeCode code, ConstructionStage stage, float progress) =>
        new(code, stage, this.AnchorX, this.AnchorY, this.Width, this.Height, progress);
}
