// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Grounds;
using Carbon.Application.World.Players.Activities;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;

namespace Carbon.Application.World.Construction.Jobs;

/// <summary>Clearing and repairing on request. Call under the world lock.</summary>
internal sealed class UpkeepOrders(
    ConstructionEngine building,
    BuildingGrid buildings,
    DefenceGrounds grounds,
    BuildOrders orders,
    ConstructionFeed feed,
    PieceChanges changes,
    ushort tickRate)
{
    private float FirstTickWork => building.Catalog.Rules.BuilderWorkPerSecond / tickRate;

    /// <summary>
    /// Cancels the blueprint under the tile (refunding delivered materials), or starts deconstructing the structure there
    /// (the first tick of work validates ownership and reach; the job then continues every tick).
    /// </summary>
    public BuildMutationOutcome Demolish(in BuildActor actor, BuildJob job, IMaterialSource materials, int tileX, int tileY)
    {
        if (grounds.IsLocked(tileX, tileY))
        {
            return BuildMutationOutcome.Fail(BuildOutcomeCode.PermissionDenied);
        }

        if (building.SiteBook.TryGetSiteAt(tileX, tileY, out int anchorX, out int anchorY, out ConstructionSite site))
        {
            StructureKind siteType = site.Type;
            BuildMutationOutcome cancelled = building.Sites.CancelBlueprint(actor, tileX, tileY, materials);
            if (cancelled.IsSuccess)
            {
                changes.SiteGone(in cancelled, siteType);
                orders.Drop(job, anchorX, anchorY);
                changes.Touched(in cancelled);
            }

            return cancelled;
        }

        if (!orders.Fits(job, tileX, tileY))
        {
            return BuildMutationOutcome.Fail(BuildOutcomeCode.BlockedByConstructionSite);
        }

        StructureKind type = buildings.TryGetStructure(tileX, tileY, out StructureTile tile) ? tile.Type : StructureKind.None;
        BuildMutationOutcome result = building.Upkeep.ApplyDeconstructionWork(actor, tileX, tileY, this.FirstTickWork, materials);
        if (result.IsSuccess && result.Stage == ConstructionStage.Removed)
        {
            changes.Gone(in result);
            orders.Drop(job, result.Footprint.AnchorX, result.Footprint.AnchorY);
        }
        else if (result.IsSuccess)
        {
            orders.Take(job, BuildJobKind.Deconstruct, result.Footprint.AnchorX, result.Footprint.AnchorY);
            feed.DeconstructionProgress(job, in result, type);
            changes.Touched(in result);
        }

        return result;
    }

    /// <summary>Starts or applies one tick of repair work on an owned damaged structure (ADR-046).</summary>
    public BuildMutationOutcome Repair(in BuildActor actor, BuildJob job, int tileX, int tileY)
    {
        if (grounds.IsLocked(tileX, tileY))
        {
            return BuildMutationOutcome.Fail(BuildOutcomeCode.PermissionDenied);
        }

        if (!orders.Fits(job, tileX, tileY))
        {
            return BuildMutationOutcome.Fail(BuildOutcomeCode.BlockedByConstructionSite);
        }

        BuildMutationOutcome result = building.Upkeep.ApplyRepairWork(actor, tileX, tileY, this.FirstTickWork);
        if (result.IsSuccess)
        {
            changes.Changed(in result);
            if (result.Progress < 1f)
            {
                orders.Take(job, BuildJobKind.Repair, result.Footprint.AnchorX, result.Footprint.AnchorY);
            }
            else if (job.Kind == BuildJobKind.Repair && job.TileX == result.Footprint.AnchorX && job.TileY == result.Footprint.AnchorY)
            {
                orders.Next(job);
            }
        }

        return result;
    }

    /// <summary>
    /// Uninstalls a <see cref="StructureDefinition.Minifiable"/> structure in place, restoring any covered floor and
    /// refunding all of its material cost (ADR-046).
    /// </summary>
    public BuildMutationOutcome Uninstall(in BuildActor actor, BuildJob job, IMaterialSource materials, int tileX, int tileY)
    {
        if (grounds.IsLocked(tileX, tileY))
        {
            return BuildMutationOutcome.Fail(BuildOutcomeCode.PermissionDenied);
        }

        BuildMutationOutcome result = building.Upkeep.TryUninstallStructure(actor, tileX, tileY, materials, out _);
        if (result.IsSuccess)
        {
            changes.Gone(in result);
            orders.Drop(job, result.Footprint.AnchorX, result.Footprint.AnchorY);
        }

        return result;
    }
}
