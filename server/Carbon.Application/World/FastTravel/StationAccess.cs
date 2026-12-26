// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using Carbon.Application.World.Players;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;
using Carbon.Simulation.World;

namespace Carbon.Application.World.FastTravel;

/// <summary>Who may use a station, and whose it is.</summary>
internal sealed class StationAccess(Lock gate, PlayerRegistry players, WorldSimulation simulation, ChunkWorld2D chunkWorld, float tileSize)
{
    /// <summary>
    /// Gets the structure owner id of the player bound to <paramref name="connectionId"/>.
    /// </summary>
    public bool TryGetOwnerId(ulong connectionId, out ulong ownerId)
    {
        lock (gate)
        {
            if (players.TryGetByConnection(connectionId, out PlayerState? state))
            {
                ownerId = StructureOwners.OwnerIdOf(state.SourceCharacter.Id);
                return true;
            }
        }

        ownerId = 0UL;
        return false;
    }

    /// <summary>
    /// Validates under a single world lock that <paramref name="connectionId"/> is within reach of an intact
    /// <paramref name="expectedKind"/> at or adjacent to (<paramref name="tileX"/>, <paramref name="tileY"/>) and
    /// outputs the player's structure <paramref name="ownerId"/>.
    /// </summary>
    public bool TryValidateStructureAccess(
        ulong connectionId,
        int tileX,
        int tileY,
        StructureKind expectedKind,
        out ulong ownerId)
    {
        lock (gate)
        {
            if (!players.TryGetByConnection(connectionId, out PlayerState? state))
            {
                ownerId = 0UL;
                return false;
            }

            ownerId = StructureOwners.OwnerIdOf(state.SourceCharacter.Id);
            return this.IsNearLocked(state, tileX, tileY, expectedKind);
        }
    }

    /// <summary>Gets whether the player is in reach of an intact station of the kind at or beside the tile. Call under the world lock.</summary>
    public bool IsNearLocked(PlayerState state, int tileX, int tileY, StructureKind expectedKind)
    {
        if (!simulation.Entities.HasTransform(state.Entity) ||
            !InteractionReach.Of(expectedKind).Covers(simulation.Entities.GetTransform(state.Entity).Position, tileSize, tileX, tileY))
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
                    st.Type == expectedKind)
                {
                    return true;
                }
            }
        }

        return false;
    }
}
