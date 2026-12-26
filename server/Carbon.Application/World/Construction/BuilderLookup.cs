// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Diagnostics.CodeAnalysis;
using Carbon.Abstractions.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Maps.Building.Placement;

namespace Carbon.Application.World.Construction;

/// <summary>The living player behind a building request, and why there is none. Call under the world lock.</summary>
internal sealed class BuilderLookup(PlayerRegistry players, BuildActors actors, TileReach reach)
{
    /// <summary>Gets what a builder reaches and sees.</summary>
    public TileReach Reach => reach;

    /// <summary>Gets the actor of a player the tick already holds.</summary>
    public bool TryCreateActor(PlayerState state, out BuildActor actor) => actors.TryCreateForOrder(state, out actor);

    /// <summary>Gets the living player of a connection who may order building.</summary>
    public bool TryResolve(ulong connectionId, [NotNullWhen(true)] out PlayerState? state, out BuildActor actor)
    {
        actor = default;
        return players.TryGetByConnection(connectionId, out state) && !state.IsDead && actors.TryCreateForOrder(state, out actor);
    }

    /// <summary>The same for a request on a tile, which must be in reach and sight.</summary>
    public bool TryResolveInSight(
        ulong connectionId,
        int tileX,
        int tileY,
        [NotNullWhen(true)] out PlayerState? state,
        out BuildActor actor,
        out WorldMutationOutcome failure)
    {
        if (!this.TryResolve(connectionId, out state, out actor))
        {
            failure = new WorldMutationOutcome(OpStatus.Forbidden, 0);
            return false;
        }

        if (!reach.IsInSight(state.Entity, tileX, tileY))
        {
            failure = new WorldMutationOutcome(OpStatus.OutOfRange, 0);
            return false;
        }

        failure = default;
        return true;
    }
}
