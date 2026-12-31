// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Construction.Placement;
using Carbon.Application.World.Players.Activities;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Placement;

namespace Carbon.Application.World.Construction.Jobs;

/// <summary>A tick of a builder's work on mending a piece. Call under the world lock.</summary>
internal sealed class RepairJob(StructureMaintenance upkeep, BuildOrders orders, PieceChanges changes)
{
    public bool Advance(BuildJob job, in BuildActor actor, float work)
    {
        BuildMutationOutcome result = upkeep.ApplyRepairWork(actor, job.TileX, job.TileY, work);
        if (result.IsSuccess)
        {
            changes.Changed(in result);
            if (result.Progress >= 1f)
            {
                orders.Next(job);
            }

            return true;
        }

        if (!BuildPauses.Holds(result.Code))
        {
            orders.Next(job);
        }

        return false;
    }
}
