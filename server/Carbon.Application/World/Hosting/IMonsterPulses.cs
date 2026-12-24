// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Players;

namespace Carbon.Application.World.Hosting;

/// <summary>Credits what a player's damage pulses did to a monster. Call under the world lock.</summary>
internal interface IMonsterPulses
{
    /// <summary>A monster died of a damage pulse whose caster is no longer in the world.</summary>
    void Died(ushort archetypeId, System.Numerics.Vector2 home);

    void Hurt(PlayerState caster, ulong monsterNetworkId, float damage, bool killed);

    void Killed(PlayerState caster, ulong monsterNetworkId, Vector2 position);
}
