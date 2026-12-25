// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;
using Carbon.Simulation.ECS;

namespace Carbon.Application.World.Hosting;

/// <summary>What a player's damage pulses do to a monster. Call under the world lock.</summary>
internal interface IMonsterPulses
{
    void Hurt(PlayerState caster, ulong monsterNetworkId, float damage, bool killed);

    /// <summary>A pulse brought a monster down, whether or not its caster is still in the world.</summary>
    void Die(Entity monster);
}
