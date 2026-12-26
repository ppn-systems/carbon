// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Combat;
using Carbon.Application.World.Players;
using Carbon.Application.World.WorldBoss;
using Carbon.Simulation.ECS;

namespace Carbon.Application.World.StatusEffects;

/// <summary>Credits what a player's damage pulses did to a monster. Call under the world lock.</summary>
internal sealed class MonsterPulses(WorldBossFight boss, RecentHurters hurters, MonsterRewardService rewards, MonsterDeathService deaths)
{
    public void Hurt(PlayerState caster, ulong monsterNetworkId, float damage, bool killed)
    {
        hurters.Note(caster, monsterNetworkId);

        // The event boss counts its damage apart (ADR-102).
        if (!boss.TryRecordPulseLocked(caster, monsterNetworkId, damage))
        {
            rewards.OnDamaged(caster, monsterNetworkId, damage, killed);
        }
    }

    /// <summary>A monster died of a damage pulse, whether or not its caster is still in the world.</summary>
    public void Die(Entity monster) => deaths.Die(monster);
}
