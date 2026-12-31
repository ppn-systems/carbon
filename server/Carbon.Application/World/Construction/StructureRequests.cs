// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using Carbon.Abstractions.World;
using Carbon.Application.World.Construction.Jobs;
using Carbon.Application.World.Construction.Materials;
using Carbon.Application.World.Construction.Placement;
using Carbon.Application.World.Players;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Construction;

/// <summary>What a player asks about a piece that stands or a site: taking down, repairing, packing up and the no-roof mark.</summary>
internal sealed class StructureRequests(
    Lock gate,
    BuilderLookup builders,
    UpkeepOrders upkeep,
    CreativeBuilding creative,
    NoRoofMarks noRoofMarks,
    PlayerMaterialSource materials,
    ChunkWorld2D chunkWorld)
{
    /// <summary>Synchronous form used by the tick and tests; handlers submit a command (ADR-017).</summary>
    public WorldMutationOutcome TryDemolish(ulong connectionId, int tileX, int tileY)
    {
        lock (gate)
        {
            if (!builders.TryResolveInSight(connectionId, tileX, tileY, out PlayerState? state, out BuildActor actor, out WorldMutationOutcome failure))
            {
                return failure;
            }

            BuildMutationOutcome result;
            if (state.IsCreative)
            {
                result = creative.Clear(actor, state.Build, tileX, tileY);
            }
            else
            {
                materials.Bind(state);
                result = upkeep.Demolish(actor, state.Build, materials, tileX, tileY);
            }

            return BuildReplies.ToOutcome(chunkWorld, in result, tileX, tileY);
        }
    }

    /// <summary>Starts or continues repair work on the owned structure at the tile (ADR-046).</summary>
    public WorldMutationOutcome TryRepair(ulong connectionId, int tileX, int tileY)
    {
        lock (gate)
        {
            if (!builders.TryResolveInSight(connectionId, tileX, tileY, out PlayerState? state, out BuildActor actor, out WorldMutationOutcome failure))
            {
                return failure;
            }

            BuildMutationOutcome result = upkeep.Repair(actor, state.Build, tileX, tileY);
            return BuildReplies.ToOutcome(chunkWorld, in result, tileX, tileY);
        }
    }

    /// <summary>Uninstalls a minifiable structure at the tile, refunding its materials and kit item (ADR-046).</summary>
    public WorldMutationOutcome TryUninstall(ulong connectionId, int tileX, int tileY)
    {
        lock (gate)
        {
            if (!builders.TryResolveInSight(connectionId, tileX, tileY, out PlayerState? state, out BuildActor actor, out WorldMutationOutcome failure))
            {
                return failure;
            }

            materials.Bind(state);
            BuildMutationOutcome result = upkeep.Uninstall(actor, state.Build, materials, tileX, tileY);
            return BuildReplies.ToOutcome(chunkWorld, in result, tileX, tileY);
        }
    }

    /// <summary>Marks or clears an open-sky no-roof zone at the tile (ADR-046 D1).</summary>
    public WorldMutationOutcome TryToggleNoRoof(ulong connectionId, int tileX, int tileY, bool noRoof)
    {
        lock (gate)
        {
            if (!builders.TryResolveInSight(connectionId, tileX, tileY, out _, out BuildActor actor, out WorldMutationOutcome failure))
            {
                return failure;
            }

            BuildOutcomeCode code = noRoofMarks.Set(actor, tileX, tileY, noRoof);
            BuildMutationOutcome result = new(code, ConstructionStage.None, Footprint.Tile(tileX, tileY), 0f);
            return BuildReplies.ToOutcome(chunkWorld, in result, tileX, tileY);
        }
    }
}
