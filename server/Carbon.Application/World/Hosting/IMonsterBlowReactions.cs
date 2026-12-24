// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;
using Carbon.Simulation.ECS;

namespace Carbon.Application.World.Hosting;

/// <summary>What else in the world answers a monster's blow on a player. Call under the world lock.</summary>
internal interface IMonsterBlowReactions
{
    /// <summary>Gets whether the player is past harming, such as on the way out of the tower.</summary>
    bool Spares(PlayerState victim);

    /// <summary>A blow got through: what the player rides, sails or was doing suffers for it.</summary>
    void Lands(PlayerState victim);

    /// <summary>A monster struck at the player, so the player's pet knows whom to answer.</summary>
    void NoteAttacker(PlayerState victim, Entity attacker);

    /// <summary>A monster's attack dealt <paramref name="dealt"/> damage.</summary>
    void Struck(Entity attacker, float dealt);
}
