// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Building;
using Carbon.Maps.Building.Placement;

namespace Carbon.Application.World.Construction;

/// <summary>A tick of a builder's work on mending a piece. Call under the world lock.</summary>
internal sealed class RepairJob(ConstructionEngine building, BuildOrders orders, PieceChanges changes)
{
    public bool Advance(BuildJob job, in BuildActor actor, float work)
    {
        BuildMutationOutcome result = building.Upkeep.ApplyRepairWork(actor, job.TileX, job.TileY, work);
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
