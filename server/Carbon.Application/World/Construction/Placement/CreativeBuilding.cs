// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Construction.Jobs;
using Carbon.Application.World.Construction.Materials;
using Carbon.Application.World.Grounds;
using Carbon.Application.World.Players.Activities;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;

namespace Carbon.Application.World.Construction.Placement;

/// <summary>Builds and clears at once, without materials and without drops (ADR-078). Call under the world lock.</summary>
internal sealed class CreativeBuilding(
    ConstructionEngine building,
    PlacementGates gates,
    DefenceGrounds grounds,
    BuildOrders orders,
    PieceChanges changes)
{
    private const float AllTheWork = 999999f;

    /// <summary>Places a piece and completes it at once.</summary>
    public BuildMutationOutcome Place(in BuildActor actor, int tileX, int tileY, StructureKind type, StructureRotation rotation)
    {
        if (gates.IsLocked(tileX, tileY, type, rotation))
        {
            return BuildMutationOutcome.Fail(BuildOutcomeCode.BlockedByExistingStructure);
        }

        if (gates.JudgePlot(actor.ActorId, type, tileX, tileY) is BuildOutcomeCode refused and not BuildOutcomeCode.Ok)
        {
            return BuildMutationOutcome.Fail(refused);
        }

        BuildMutationOutcome placed = building.Sites.PlaceBlueprint(actor, tileX, tileY, type, rotation);
        if (!placed.IsSuccess)
        {
            return placed;
        }

        _ = building.Sites.DeliverMaterials(actor, FreeMaterials.Instance, placed.Footprint.AnchorX, placed.Footprint.AnchorY);
        BuildMutationOutcome completed = building.Sites.ApplyConstructionWork(actor, placed.Footprint.AnchorX, placed.Footprint.AnchorY, AllTheWork);
        BuildMutationOutcome result = completed.IsSuccess ? completed : placed;
        if (completed.Stage == ConstructionStage.Complete)
        {
            changes.Came(in result, type, (type, rotation), builder: null);
        }
        else
        {
            changes.Changed(in result);
        }

        return result;
    }

    /// <summary>Cancels a blueprint or removes a completed piece.</summary>
    public BuildMutationOutcome Clear(in BuildActor actor, BuildJob job, int tileX, int tileY)
    {
        if (grounds.IsLocked(tileX, tileY))
        {
            return BuildMutationOutcome.Fail(BuildOutcomeCode.PermissionDenied);
        }

        if (building.SiteBook.TryGetSiteAt(tileX, tileY, out int anchorX, out int anchorY, out ConstructionSite site))
        {
            StructureKind siteType = site.Type;
            BuildMutationOutcome cancelled = building.Sites.CancelBlueprint(actor, tileX, tileY, FreeMaterials.Instance);
            if (cancelled.IsSuccess)
            {
                changes.SiteGone(in cancelled, siteType);
                orders.Drop(job, anchorX, anchorY);
                changes.Touched(in cancelled);
            }

            return cancelled;
        }

        BuildMutationOutcome result = building.Upkeep.ApplyDeconstructionWork(actor, tileX, tileY, AllTheWork, FreeMaterials.Instance);
        if (result.IsSuccess)
        {
            if (result.Stage == ConstructionStage.Removed)
            {
                changes.Gone(in result);
            }
            else
            {
                changes.Changed(in result);
            }

            orders.Drop(job, result.Footprint.AnchorX, result.Footprint.AnchorY);
        }

        return result;
    }
}
