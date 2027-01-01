// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Construction.Placement;
using Carbon.Application.World.Players.Activities;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;

namespace Carbon.Application.World.Construction.Jobs;

/// <summary>A tick of a builder's work on taking a piece down. Call under the world lock.</summary>
internal sealed class TakeDownJob(
    StructureMaintenance upkeep,
    BuildingGrid buildings,
    BuildOrders orders,
    ConstructionFeed feed,
    PieceChanges changes)
{
    public bool Advance(BuildJob job, in BuildActor actor, IMaterialSource materials, float work)
    {
        int x = job.TileX;
        int y = job.TileY;
        StructureKind type = buildings.TryGetStructure(x, y, out StructureTile tile) ? tile.Type : StructureKind.None;
        BuildMutationOutcome result = upkeep.ApplyDeconstructionWork(actor, x, y, work, materials);
        if (result.IsSuccess && result.Stage == ConstructionStage.Removed)
        {
            changes.Gone(in result, (type, 1f));
            orders.Next(job);
            return true;
        }

        if (result.IsSuccess)
        {
            feed.DeconstructionProgress(job, in result, type);
        }
        else if (!BuildPauses.Holds(result.Code))
        {
            feed.Change(Footprint.Tile(x, y), type, StructureRotation.North, ConstructionStage.Removed, 0f, isDeconstruction: true);
            orders.Next(job);
        }

        return result.IsSuccess;
    }
}
