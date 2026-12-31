// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;

namespace Carbon.Application.World.Construction.Placement;

/// <summary>Marks or clears an open-sky no-roof zone after the ownership check (ADR-046). Call under the world lock.</summary>
internal sealed class NoRoofMarks(StructureRights rights, BuildingGrid buildings, PieceChanges changes)
{
    public BuildOutcomeCode Set(in BuildActor actor, int tileX, int tileY, bool noRoof)
    {
        BuildOutcomeCode right = rights.JudgeRoofMark(actor, tileX, tileY);
        if (right != BuildOutcomeCode.Ok)
        {
            return right;
        }

        if (buildings.SetNoRoof(tileX, tileY, noRoof))
        {
            changes.Changed(new BuildMutationOutcome(BuildOutcomeCode.Ok, ConstructionStage.Complete, Footprint.Tile(tileX, tileY), 1f));
        }

        return BuildOutcomeCode.Ok;
    }
}
