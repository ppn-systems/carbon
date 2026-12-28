// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Application.World.Progression;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Economy.WorldBoss;

namespace Carbon.Application.World.WorldBoss;

/// <summary>Turns a defeated boss into a claim for everyone who earned one. Call under the world lock.</summary>
internal sealed class WorldBossSpoils(
    WorldBossFight fight,
    BossClaimBoard claims,
    TimeProvider time,
    CharacterProgressionService progression,
    CreatureSystems creatures,
    MonsterCatalog catalog)
{
    public void ClaimLocked(WorldBossDocument settings)
    {
        long expires = time.GetUtcNow().ToUnixTimeSeconds() + settings.OfflineClaimSeconds;

        // ADR-102 D6: no more experience than an ordinary lair boss of that level gives.
        ulong experience = progression.Config.KillReward.ComputeRankedKillReward(
            fight.LairHealth / catalog.Toughness.Health, fight.Level, MonsterRankPolicy.GetExperienceMultiplier(creatures.Spawner.Ranks, MonsterRank.Boss), isNight: false);
        foreach (KeyValuePair<Guid, BossContribution> fighter in fight)
        {
            if (WorldBossRules.Qualifies(settings, fighter.Value.Damage, fight.MaxHealth, fighter.Value.Hits, fighter.Value.NearSeconds))
            {
                lock (claims.Gate)
                {
                    claims.Claims.Add(new BossClaim(
                        fighter.Key, fight.Turn, expires, fight.Monster, fight.Archetype, fight.Level, experience));
                }
            }
        }
    }
}
