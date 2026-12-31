// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Carbon.Abstractions.World.Admin;
using Carbon.Application.World.Players;
using Carbon.Application.World.War.Arena;
using Carbon.Contracts.Common;
using Carbon.Maps.Streaming;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Admin;

/// <summary>
/// The target rules of admin commands: who is meant (a player who is connected and placed in the world), where the act
/// starts, and whether a guild war refuses it. Call under the world lock.
/// </summary>
internal sealed class AdminTargets(PlayerRegistry players, WorldSimulation simulation, ChunkWorld2D chunkWorld)
{
    /// <summary>The target connection, or the actor when there is none; null when that player is not placed in the world.</summary>
    public PlayerState? ResolveTargetPlayerLocked(ulong targetConnId, ulong actorConnId)
    {
        ulong id = targetConnId != 0UL ? targetConnId : actorConnId;
        if (id != 0UL && players.TryGetByConnection(id, out PlayerState? state) && simulation.Entities.HasTransform(state.Entity))
        {
            return state;
        }

        return null;
    }

    /// <summary>
    /// The player a command acts on when it would only take a war fighter out: what the fighter had before the war
    /// replaces what the command gave on the way home (ADR-097 D5).
    /// </summary>
    /// <returns><see langword="false"/> with the answer to send when nobody is meant or the war refuses.</returns>
    public bool TryFindOutOfWarLocked(WorldAdminRequest req, [NotNullWhen(true)] out PlayerState? target, out WorldAdminOutcome refusal)
    {
        target = this.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        WorldAdminOutcome? refused = target is null ? WorldAdminOutcome.Failed(OpStatus.NotFound) : RefuseWarFighter(target);
        refusal = refused.GetValueOrDefault();
        return refused is null;
    }

    /// <summary>The refusal of a command on a war fighter, or null for anyone else.</summary>
    public static WorldAdminOutcome? RefuseWarFighter(PlayerState target) =>
        target.Bout is WarFighter ? WorldAdminOutcome.Failed(OpStatus.Conflict) : null;

    /// <summary>Where the actor stands, or the spawn for an actor who has no body here.</summary>
    public Vector2 OriginLocked(ulong actorConnId)
    {
        PlayerState? anchor = this.ResolveTargetPlayerLocked(actorConnId, 0UL);
        return anchor is not null ? simulation.Entities.GetTransform(anchor.Entity).Position : chunkWorld.SpawnWorldPosition;
    }

    /// <summary>Where a selector measures from: as <see cref="OriginLocked"/>, but an actor that names itself must be here.</summary>
    public bool TrySelectorOriginLocked(ulong actorConnId, out Vector2 origin)
    {
        origin = this.OriginLocked(actorConnId);
        return actorConnId == 0UL || this.ResolveTargetPlayerLocked(actorConnId, 0UL) is not null;
    }
}
