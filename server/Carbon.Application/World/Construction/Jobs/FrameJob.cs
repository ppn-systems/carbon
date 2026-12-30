// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Construction.Materials;
using Carbon.Application.World.Construction.Placement;
using Carbon.Application.World.Grounds;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Activities;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;

namespace Carbon.Application.World.Construction.Jobs;

/// <summary>A tick of a builder's work on a frame. Call under the world lock.</summary>
internal sealed class FrameJob(
    ConstructionEngine building,
    DefenceGrounds grounds,
    SiteSupply supply,
    BuildOrders orders,
    BuildPauses pauses,
    ConstructionFeed feed,
    PieceChanges changes)
{
    public bool Advance(PlayerState builder, in BuildActor actor, IMaterialSource materials, float work)
    {
        BuildJob job = builder.Build;
        int x = job.TileX;
        int y = job.TileY;

        // A replacement ordered before the battle waits while its old structure lies broken (ADR-096 D4).
        if (grounds.IsLocked(x, y))
        {
            return false;
        }

        _ = building.SiteBook.TryGetSiteAt(x, y, out _, out _, out ConstructionSite site);
        BuildActor equipped = supply.Supply(in actor, site, x, y);
        if (site is { Stage: ConstructionStage.Blueprint })
        {
            BuildMutationOutcome delivered = building.Sites.DeliverMaterials(actor, materials, x, y);
            if (delivered.IsSuccess)
            {
                changes.Touched(in delivered);
            }
        }

        BuildMutationOutcome result = building.Sites.ApplyConstructionWork(equipped, x, y, work, materials);
        if (result.IsSuccess && result.Stage == ConstructionStage.Complete)
        {
            // Only a site is finished, so there was one.
            changes.Came(in result, site.Type, (StructureKind.None, StructureRotation.North), builder);
            orders.Next(job);
            return true;
        }

        if (result.IsSuccess)
        {
            changes.Touched(in result);
            job.Told.Forget(x, y);
        }
        else if (!BuildPauses.Holds(result.Code))
        {
            orders.Next(job);
            return false;
        }
        else
        {
            pauses.Note(job, builder.Session.ConnectionId, result.Code);
        }

        feed.SiteProgress(job, x, y, force: false);
        return result.IsSuccess;
    }
}
