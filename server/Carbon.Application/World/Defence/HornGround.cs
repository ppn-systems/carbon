// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Players;
using Carbon.Contracts.Adventures.Defence;
using Carbon.Contracts.Common.Worlds;
using Carbon.Maps.Building.Defence;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Defence;

/// <summary>
/// Where a war horn works (ADR-096 D1): in the overworld, away from villages, beside a guard post that is the blower's own
/// and no faction's. Call under the world lock.
/// </summary>
internal sealed class HornGround(
    WorldSimulation simulation, ChunkWorld2D chunkWorld, GuardPosts posts, StructureCatalog catalog, WorldKind worldKind,
    int villageSafeMarginTiles, float tileSize)
{
    private readonly Func<int, int, bool> _stands = posts.Stands;

    /// <summary>Gets the tile a living player blows from.</summary>
    public bool TryGetBlower(PlayerState state, out int tileX, out int tileY)
    {
        tileX = tileY = 0;
        if (state.IsDead || !simulation.Entities.IsAlive(state.Entity) || !simulation.Entities.HasTransform(state.Entity))
        {
            return false;
        }

        Vector2 position = simulation.Entities.GetTransform(state.Entity).Position;
        tileX = TileSpace.TileOf(position.X, tileSize);
        tileY = TileSpace.TileOf(position.Y, tileSize);
        return true;
    }

    /// <summary>
    /// Gets why the ground refuses the horn, or null with the post it calls and the post's owner. The tile given back is
    /// the post's, or the blower's where no post was looked at or found.
    /// </summary>
    public DefencePhase? Judge(PlayerState state, int tileX, int tileY, out int postX, out int postY, out ulong ownerId)
    {
        postX = tileX;
        postY = tileY;
        ownerId = 0UL;
        if (worldKind != WorldKind.Overworld ||
            chunkWorld.Generator.Landmarks?.IsNearAny(tileX, tileY, villageSafeMarginTiles) == true)
        {
            return DefencePhase.Forbidden;
        }

        int reach = catalog.Rules.Defence.HornReachTiles;
        if (!PostSearch.TryFind(reach, tileX, tileY, _stands, out postX, out postY))
        {
            return DefencePhase.NoPost;
        }

        ownerId = chunkWorld.Records.TryGetRecord(postX, postY, out StructureRecord record) ? record.OwnerId : 0UL;
        if (StructureOwners.IsFaction(ownerId))
        {
            ownerId = 0UL;
            return DefencePhase.Forbidden;
        }

        return ownerId == StructureOwners.OwnerIdOf(state.SourceCharacter.Id) ? null : DefencePhase.NoRights;
    }
}
