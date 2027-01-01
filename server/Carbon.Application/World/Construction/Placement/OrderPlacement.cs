// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Construction.Jobs;
using Carbon.Application.World.Players.Activities;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;

namespace Carbon.Application.World.Construction.Placement;

/// <summary>Places a blueprint, or takes up an open frame, and makes it the builder's order. Call under the world lock.</summary>
internal sealed class OrderPlacement(
    ConstructionSites sites,
    SiteBook siteBook,
    PlacementGates gates,
    BuildOrders orders,
    ConstructionFeed feed,
    PieceChanges changes)
{
    /// <summary>
    /// Places a blueprint and delivers what is carried, or takes up the work on an open frame of the same piece. It is the
    /// builder's work at once, or, as a further frame of one drag (<paramref name="batchPosition"/> above 0), the next but
    /// <paramref name="batchPosition"/> - 1. <paramref name="heldBack"/> says that there was no room for the order.
    /// </summary>
    public BuildMutationOutcome Place(
        in BuildActor actor,
        BuildJob job,
        IMaterialSource materials,
        in PiecePlacement piece,
        int batchPosition,
        out bool heldBack)
    {
        heldBack = false;
        (int tileX, int tileY, StructureKind type, StructureRotation rotation) = piece;
        if (gates.IsLocked(tileX, tileY, type, rotation))
        {
            return BuildMutationOutcome.Fail(BuildOutcomeCode.BlockedByExistingStructure);
        }

        BuildMutationOutcome placed = sites.FindFrame(actor, tileX, tileY, type);
        bool resumes = placed.IsSuccess;
        if (!resumes && gates.JudgePlot(actor.ActorId, type, tileX, tileY) is BuildOutcomeCode refused and not BuildOutcomeCode.Ok)
        {
            return BuildMutationOutcome.Fail(refused);
        }

        int anchorX = resumes ? placed.Footprint.AnchorX : tileX;
        int anchorY = resumes ? placed.Footprint.AnchorY : tileY;
        if (batchPosition == 0 ? !orders.Fits(job, anchorX, anchorY) : !BuildOrders.FitsBehind(job, anchorX, anchorY))
        {
            heldBack = true;
            return BuildMutationOutcome.Fail(BuildOutcomeCode.BlockedByConstructionSite);
        }

        if (!resumes)
        {
            placed = sites.PlaceBlueprint(actor, tileX, tileY, type, rotation);
            if (!placed.IsSuccess)
            {
                return placed;
            }

            // A new frame: what was told of one that stood here says nothing about it.
            job.Told.Forget(placed.Footprint.AnchorX, placed.Footprint.AnchorY);
        }

        BuildMutationOutcome delivered = sites.DeliverMaterials(actor, materials, placed.Footprint.AnchorX, placed.Footprint.AnchorY);
        if (!resumes && FrameLimit.IsOneTooMany(siteBook, placed.Footprint.AnchorX, placed.Footprint.AnchorY))
        {
            sites.Withdraw(placed.Footprint.AnchorX, placed.Footprint.AnchorY);
            heldBack = true;
            return BuildMutationOutcome.Fail(BuildOutcomeCode.PermissionDenied);
        }

        if (batchPosition == 0)
        {
            orders.Take(job, BuildJobKind.Construct, placed.Footprint.AnchorX, placed.Footprint.AnchorY);
        }
        else
        {
            BuildOrders.QueueBehind(job, batchPosition - 1, placed.Footprint.AnchorX, placed.Footprint.AnchorY);
        }

        changes.Touched(in placed);
        if (job.IsConstructing(placed.Footprint.AnchorX, placed.Footprint.AnchorY))
        {
            feed.SiteProgress(job, placed.Footprint.AnchorX, placed.Footprint.AnchorY, force: true);
        }
        else
        {
            feed.SiteState(placed.Footprint.AnchorX, placed.Footprint.AnchorY);
        }

        return delivered.IsSuccess ? delivered : placed;
    }
}
