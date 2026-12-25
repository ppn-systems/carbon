// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Entities;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Economy;
using Carbon.Economy.Currency;
using Carbon.Economy.Loot;
using Carbon.Primitives.Random;
using Carbon.Progression.Config;

namespace Carbon.BalanceSim;

/// <summary>What a kill gives: combat Power, Potential and the loot of the monster's table.</summary>
internal sealed class Spoils(BalanceContent content, CharacterState state, Training training, GameplayKey key)
{
    private readonly GameEconomy _economy = content.Economy;
    private readonly ProgressionConfig _progression = content.Progression;
    private LootPityState _pity;

    /// <summary>Gives the character its share of a kill.</summary>
    /// <param name="def">Monster killed.</param>
    /// <param name="monster">Its stats.</param>
    /// <param name="rank">Its rank.</param>
    /// <param name="isNight">Whether it was night.</param>
    /// <param name="partyDivisor">Members who share the reward.</param>
    public void Take(MonsterDefinition def, in ScaledMonsterStats monster, MonsterRank rank, bool isNight, int partyDivisor = 1)
    {
        // ADR-080: uncapped SM + TN reward from the monster's finite ExperiencePool, proportional to damage share in a party.
        int attackerStage = _progression.GetEquivalentStage(state.Hero.Power);
        float rankXp = MonsterRankPolicy.GetExperienceMultiplier(content.Creatures.Spawning.Ranks, rank);
        ulong ranked = _progression.ComputeRankedKillReward(monster.MaxHealth, monster.Level, rankXp, isNight);
        ulong reward = Math.Max(1UL, _progression.ScaleKillReward(ranked, monster.Level, attackerStage) / (ulong)Math.Max(1, partyDivisor));
        state.Hero.Power = state.Hero.Power <= ulong.MaxValue - reward ? state.Hero.Power + reward : ulong.MaxValue;

        training.Receive(reward);

        if (_economy.Loot.TryGet(def.LootTableId, out LootTable? table))
        {
            int rolls = 1 + MonsterRankPolicy.GetBonusLootRolls(content.Creatures.Spawning.Ranks, rank);
            LootContext context = new(monster.Level, attackerStage, table.IsElite, table.IsBoss);
            Span<LootDrop> drops = stackalloc LootDrop[32];
            for (int r = 0; r < rolls; r++)
            {
                state.Tick++;
                DeterministicRandom random = LootRoller.CreateRandom(key, state.Tick, (ulong)r);
                LootRollOutcome outcome = LootRoller.Roll(table, context, ref random, ref _pity, drops);
                _ = state.Wallet.TryCredit(CurrencyKind.Gold, outcome.Gold, CurrencyReason.MonsterLoot, state.Tick);
                _ = state.Wallet.TryCredit(CurrencyKind.Diamond, outcome.Diamonds, CurrencyReason.MonsterLoot, state.Tick);
                for (int d = 0; d < outcome.ItemCount; d++)
                {
                    state.Stock.Obtain(drops[d].ItemId, drops[d].Quantity);
                }
            }
        }
    }
}
