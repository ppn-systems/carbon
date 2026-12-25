// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Caverns;
using Carbon.Application.World.Combat;
using Carbon.Application.World.Players;
using Carbon.Application.World.WorldBoss;

namespace Carbon.Application.World.StatusEffects;

/// <summary>Credits what a player's damage pulses did to a monster. Call under the world lock.</summary>
internal sealed class MonsterPulses(CavernCryptCoordinator crypts, WorldBossService worldBoss, MonsterRewardService rewards)
{
    /// <summary>A monster died of a damage pulse whose caster is no longer in the world.</summary>
    public void Died(ushort archetypeId, Vector2 home) => crypts.OnMonsterDiedLocked(archetypeId, home);

    public void Hurt(PlayerState caster, ulong monsterNetworkId, float damage, bool killed)
    {
        // The event boss counts its damage apart (ADR-102).
        if (!worldBoss.TryRecordPulseLocked(caster, monsterNetworkId, damage))
        {
            rewards.OnDamaged(caster, monsterNetworkId, damage, killed);
        }
    }

    public void Killed(PlayerState caster, ulong monsterNetworkId, Vector2 position) =>
        rewards.OnKilled(caster, monsterNetworkId, position);
}
