// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;

namespace Carbon.Application.World.Admin;

/// <summary>Finds the player an admin command acts on. Call under the world lock.</summary>
internal interface IAdminTargets
{
    /// <summary>The target connection, or the actor when there is none; null when that player is not placed in the world.</summary>
    PlayerState? ResolveTargetPlayerLocked(ulong targetConnId, ulong actorConnId);
}
