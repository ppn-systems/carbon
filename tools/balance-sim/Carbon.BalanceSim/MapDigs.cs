// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Entities.Presence;
using Carbon.Economy.Currency;
using Carbon.Economy.Loot;
using Carbon.Economy.Treasure;
using Carbon.Primitives.Random;

namespace Carbon.BalanceSim;

/// <summary>
/// The treasure maps the kills drop (ADR-088), dug one after another: each costs the way there and the digging and gives
/// the roll of its treasure, with the next map when the roll holds one.
/// </summary>
internal sealed class MapDigs(BalanceContent content, BalanceProfile profile, CharacterState state, GameplayKey key)
{
    private readonly Queue<TreasureMap> _held = new();
    private ulong _rolls;

    /// <summary>Gets the maps not yet dug.</summary>
    public int Held => _held.Count;

    /// <summary>Rolls the map a kill may drop, with the penalty for a kill far below the hero.</summary>
    /// <param name="rank">Rank of the monster.</param>
    /// <param name="monsterLevel">Its level.</param>
    /// <param name="heroStage">Equivalent stage of the hero.</param>
    public void Note(MonsterRank rank, int monsterLevel, int heroStage)
    {
        if (content.Economy.Treasure is not { } table || !TreasureTable.CanCarryMap(rank))
        {
            return;
        }

        DeterministicRandom random = key.CreateRandom(GameplayDomain.Treasure, ++_rolls, 0UL);
        if (!table.RollKillMap(rank, ref random))
        {
            return;
        }

        int keep = LootTable.ComputeItemDropKeepPercent(
            content.Economy.Config.ItemDropLevelPenalty, monsterLevel, heroStage, rank == MonsterRank.Boss);
        if (keep >= 100 || (keep > 0 && random.NextInt(0, 100) < keep))
        {
            _held.Enqueue(table.MapForLevel(monsterLevel));
        }
    }

    /// <summary>Digs every map held.</summary>
    public void Dig()
    {
        if (content.Economy.Treasure is not { } table)
        {
            return;
        }

        Span<TreasureDrop> drops = stackalloc TreasureDrop[TreasureTable.MaxDrops];
        while (_held.TryDequeue(out TreasureMap? map))
        {
            state.SpendOnSource(profile.BossSearchSeconds + table.Settings.DigSeconds);
            DeterministicRandom random = key.CreateRandom(GameplayDomain.Treasure, ++_rolls, 1UL);
            int count = table.Roll(map, ref random, drops, out long gold);
            _ = state.Wallet.TryCredit(CurrencyKind.Gold, gold, CurrencyReason.Treasure, ++state.Tick);
            for (int i = 0; i < count; i++)
            {
                if (table.TryGetMap(drops[i].ItemId, out TreasureMap next))
                {
                    _held.Enqueue(next);
                }
                else
                {
                    state.Stock.Obtain(drops[i].ItemId, drops[i].Quantity);
                }
            }
        }
    }
}
