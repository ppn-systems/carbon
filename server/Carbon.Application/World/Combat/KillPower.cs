// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Parties;
using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;
using Carbon.Contracts.Entities.Presence;
using Carbon.Progression.Rewards;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Combat;

/// <summary>
/// The power of a monster's finite pool: the share of a hit and the rest at death, for a lone player or split between
/// the members of a party (ADR-101 D4). Call under the world lock.
/// </summary>
internal sealed class KillPower(
    WorldSimulation simulation,
    Dictionary<ulong, NpcActorProfile> actorsByNetworkId,
    CharacterProgressionService progression,
    PowerAwardService power,
    PartyNearby nearby,
    TimeProvider time,
    bool singleplayerMode)
{
    /// <summary>Pays what one hit takes from the pool, so that the kill does not pay it again.</summary>
    public void GrantHitLocked(PlayerState attacker, ulong monsterNetworkId, in NpcActorProfile meta, float effectiveDamage, bool isKilled)
    {
        // A party splits the hit between the members near the monster; a lone player is paid by their own stage.
        if (nearby.HasParties &&
            simulation.TryGetEntityByNetworkId(monsterNetworkId, out Entity hit) &&
            simulation.Entities.HasTransform(hit))
        {
            PartyShare share = nearby.Collect(attacker, simulation.Entities.GetTransform(hit).Position);
            if (share.IsShared(attacker))
            {
                actorsByNetworkId[monsterNetworkId] = meta.WithExperiencePool(
                    meta.ExperiencePool.AccrueBase(meta.MaxHealth, effectiveDamage, isKilled, out ulong basePoints));
                this.SplitLocked(share, basePoints, meta.Level);
                return;
            }
        }

        KillRewardPool updated = meta.ExperiencePool.GrantHit(
            progression.Config,
            meta.MaxHealth,
            meta.Level,
            attacker.Power,
            effectiveDamage,
            isKilled,
            out ulong reward);
        actorsByNetworkId[monsterNetworkId] = meta.WithExperiencePool(updated);

        if (reward > 0UL)
        {
            power.GrantKill(attacker, reward);
        }
    }

    /// <summary>Pays what is left of the pool when the monster dies, to <paramref name="share"/> or to the killer alone.</summary>
    public void GrantRestLocked(PlayerState attacker, PartyShare share, in NpcActorProfile meta)
    {
        if (share.IsShared(attacker))
        {
            this.SplitLocked(share, meta.ExperiencePool.RemainingBase, meta.Level);
            if (singleplayerMode)
            {
                for (int i = 0; i < share.Count; i++)
                {
                    this.TeachOnKillLocked(share[i], meta.Level, meta.Rank);
                }
            }

            return;
        }

        _ = meta.ExperiencePool.DrainRemaining(progression.Config, meta.Level, attacker.Power, out ulong remaining);
        if (remaining > 0UL)
        {
            power.GrantKill(attacker, remaining);
        }

        if (singleplayerMode)
        {
            this.TeachOnKillLocked(attacker, meta.Level, meta.Rank);
        }
    }

    private void TeachOnKillLocked(PlayerState player, ushort monsterLevel, MonsterRank rank)
    {
        if (!player.Progression.IsTrainingSkill)
        {
            return;
        }

        int stage = progression.Config.StagePower.GetEquivalentStage(player.Power);
        long trimSeconds = progression.Config.SkillTraining.ComputeSingleplayerKillTrimSeconds(stage, monsterLevel, rank);
        if (trimSeconds > 0L)
        {
            _ = progression.TryShortenSkillTraining(player, trimSeconds, time.GetUtcNow().ToUnixTimeMilliseconds());
        }
    }

    private void SplitLocked(PartyShare share, ulong basePoints, ushort monsterLevel)
    {
        if (basePoints == 0UL)
        {
            return;
        }

        ulong units = PartyRewardSplit.ShareUnits(basePoints, share.Count);
        for (int i = 0; i < share.Count; i++)
        {
            PlayerState member = share[i];
            double carry = member.PartyRewardCarry;
            ulong reward = PartyRewardSplit.Pay(
                progression.Config.KillReward,
                units,
                monsterLevel,
                progression.Config.StagePower.GetEquivalentStage(member.Power),
                ref carry);
            member.PartyRewardCarry = carry;
            power.GrantKill(member, reward);
        }
    }
}
