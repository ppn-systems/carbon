// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Bounties;

/// <summary>Whether a player stands at a bounty board. Call under the world lock.</summary>
internal sealed class BountyBoardReach(WorldSimulation simulation, ChunkWorld2D chunkWorld, float tileSize)
{
    public bool IsNearLocked(PlayerState state, int tileX, int tileY)
    {
        if (!simulation.Entities.HasTransform(state.Entity) ||
            !InteractionReach.Of(StructureKind.BountyBoard).Covers(simulation.Entities.GetTransform(state.Entity).Position, tileSize, tileX, tileY))
        {
            return false;
        }

        for (int oy = -1; oy <= 1; oy++)
        {
            for (int ox = -1; ox <= 1; ox++)
            {
                if (chunkWorld.Buildings.TryGetStructure(tileX + ox, tileY + oy, out StructureTile st) &&
                    st.IsOccupied &&
                    !st.IsDestroyed &&
                    st.Type == StructureKind.BountyBoard)
                {
                    return true;
                }
            }
        }

        return false;
    }
}
