// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Simulation.ECS;

namespace Carbon.Application.World.Hosting;

/// <summary>Ends, restores and hides a player's life by the world's death rules. Call under the world lock.</summary>
internal interface IPlayerFates
{
    /// <summary>Kills a player; a <paramref name="killerArchetype"/> names a killer that may be gone from the world.</summary>
    void Kill(PlayerState victim, ulong killerNetworkId, Vector2 deathPos, DeathCause cause, ushort killerArchetype = 0);

    void Respawn(PlayerState state, bool teleportToSanctuary);

    /// <summary>Makes the monsters around <paramref name="deathPos"/> forget a player who is down.</summary>
    void DropAggro(Entity victim, Vector2 deathPos);
}
