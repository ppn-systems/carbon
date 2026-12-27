// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Bounties;

/// <summary>Whether a player stands at a bounty board. Call under the world lock.</summary>
internal sealed class BountyBoardReach(WorldSimulation simulation, ChunkWorld2D chunkWorld)
{
    public bool IsNearLocked(PlayerState state, int tileX, int tileY) =>
        simulation.Entities.HasTransform(state.Entity) &&
        chunkWorld.Hand.ReachesBeside(
            simulation.Entities.GetTransform(state.Entity).Position, tileX, tileY, StructureKind.BountyBoard,
            InteractionReach.Of(StructureKind.BountyBoard));
}
