// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Economy.Currency;
using Carbon.Economy.WorldBoss;
using Carbon.Primitives.Random;
using Carbon.Progression.Config;

namespace Carbon.BalanceSim;

/// <summary>
/// The world boss (ADR-102): one turn in each period played, the hero one of a party as large as at a lair. A share is the
/// roll of the engine's table and the experience of a lair boss. A boss too strong for the party is left alone, and one that
/// outlasts the fight gives nothing.
/// </summary>
internal sealed class WorldBossTurns(
    BalanceContent content, BalanceProfile profile, CharacterState state, CombatModel combat, PowerIncome power, GameplayKey key)
{
    private long _turn;

    /// <summary>Gets the turns whose boss fell.</summary>
    public int Kills { get; private set; }

    /// <summary>Plays the turns that have come round.</summary>
    public void Collect()
    {
        if (content.Economy.WorldBoss is not { } table)
        {
            return;
        }

        long due = (long)(state.Seconds / table.Settings.PeriodSeconds);
        while (_turn < due)
        {
            this.Play(table, ++_turn);
        }
    }

    private void Play(WorldBossTable table, long turn)
    {
        WorldBossDocument settings = table.Settings;
        string monster = settings.Species[WorldBossRules.PickSpecies(key, turn, settings.Species.Count)].Monster;
        MonsterDefinition def = content.Creatures.Catalog.GetDefinition(content.Creatures.Catalog.GetIndex(monster));
        int level = Math.Clamp(state.Hero.Level, settings.MinLevel, settings.MaxLevel);
        ScaledMonsterStats lair = content.Scaling.ComputeAtLevel(level, 0, isNight: false, def);
        int party = Math.Clamp(profile.BossPartySize, 1, settings.MaxScaledPlayers);
        double share = WorldBossRules.MaxHealth(settings, lair.MaxHealth, party, isAlone: false) / lair.MaxHealth / party;
        ScaledMonsterStats boss = combat.Monster(def, level, isNight: false, MonsterRank.Boss);
        double seconds = combat.TimeToKill(state.Hero, in state.Stats, def, in boss) * share;

        // As at a lair: a boss that fells the party before it falls is left alone.
        if (combat.TimeToDie(def, in boss, MonsterRank.Boss, in state.Stats) * party <= seconds)
        {
            return;
        }

        state.SpendOnSource(profile.BossSearchSeconds + Math.Min(seconds, settings.DurationSeconds));
        if (!(seconds <= settings.DurationSeconds))
        {
            return;
        }

        this.Kills++;
        ProgressionConfig progression = content.Progression;
        int stage = progression.StagePower.GetEquivalentStage(state.Hero.Power);
        ulong experience = progression.KillReward.ComputeRankedKillReward(
            lair.MaxHealth, level, MonsterRankPolicy.GetExperienceMultiplier(content.Creatures.Spawning.Ranks, MonsterRank.Boss), isNight: false);
        DeterministicRandom random = key.CreateRandom(GameplayDomain.WorldBoss, (ulong)turn, 2UL);
        WorldBossReward reward = table.Roll(
            monster, stage, content.Economy.HunterIncome.GoldPerHour(stage, stage) * settings.RewardHuntingHours, content.Economy.Prices, ref random);

        _ = state.Wallet.TryCredit(CurrencyKind.Gold, reward.Gold, CurrencyReason.WorldBoss, ++state.Tick);
        state.Stock.Obtain(reward.MaterialId, reward.MaterialCount);
        state.Stock.Obtain(reward.BossMaterialId, reward.BossMaterialId == 0U ? 0 : 1);
        state.Stock.Obtain(reward.SignatureId, reward.SignatureId == 0U ? 0 : 1);
        power.Grant(progression.KillReward.ScaleKillReward(experience, level, stage));
    }
}
