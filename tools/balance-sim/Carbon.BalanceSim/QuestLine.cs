// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Economy;
using Carbon.Economy.Currency;
using Carbon.Items.Definitions;
using Carbon.Progression.Quests;

namespace Carbon.BalanceSim;

/// <summary>
/// The quest chain (ADR-107): each quest once, in order, spread between the level goals that hold it up. A tower or world
/// boss goal waits for the deed; a rift quest is skipped, which pays nothing, as rifts are not played.
/// </summary>
internal sealed class QuestLine
{
    private readonly GameEconomy _economy;
    private readonly QuestCatalog _chain;
    private readonly BalanceProfile _profile;
    private readonly CharacterState _state;
    private readonly PowerIncome _power;
    private readonly Func<int> _towerCleared;
    private readonly Func<int> _worldBossKills;
    private readonly int[] _dueLevel;

    public QuestLine(BalanceContent content, BalanceProfile profile, CharacterState state, PowerIncome power, Func<int> towerCleared, Func<int> worldBossKills)
    {
        ArgumentNullException.ThrowIfNull(content);
        _economy = content.Economy;
        _chain = content.Quests;
        _profile = profile;
        _state = state;
        _power = power;
        _towerCleared = towerCleared;
        _worldBossKills = worldBossKills;
        _dueLevel = DueLevels(_chain);
    }

    /// <summary>Gets the quests done, the skipped ones with them.</summary>
    public int Completed { get; private set; }

    /// <summary>Hands in every quest that is due at a level.</summary>
    /// <param name="level">Current level.</param>
    public void Collect(int level)
    {
        while (this.Completed < _chain.Count && _dueLevel[this.Completed] <= level)
        {
            QuestDefinition quest = _chain[this.Completed];
            if (quest.Kind == QuestGoalKind.RiftTier)
            {
                this.Completed++;
                continue;
            }

            if (!this.IsMet(quest))
            {
                return;
            }

            this.Pay(quest);
            this.Completed++;
        }
    }

    private static int[] DueLevels(QuestCatalog chain)
    {
        int[] due = new int[chain.Count];
        int fromIndex = -1;
        int fromLevel = 1;
        for (int i = 0; i < chain.Count; i++)
        {
            if (chain[i].Kind != QuestGoalKind.Realm)
            {
                continue;
            }

            int toLevel = Math.Max(fromLevel, chain[i].Count);
            for (int q = fromIndex + 1; q <= i; q++)
            {
                due[q] = fromLevel + ((toLevel - fromLevel) * (q - fromIndex) / (i - fromIndex));
            }

            fromIndex = i;
            fromLevel = toLevel;
        }

        // Past the last level goal nothing holds the chain up but its own deeds.
        for (int q = fromIndex + 1; q < chain.Count; q++)
        {
            due[q] = fromLevel;
        }

        return due;
    }

    private bool IsMet(QuestDefinition quest)
    {
        if (quest.Kind == QuestGoalKind.TowerFloor)
        {
            return _towerCleared() >= quest.Count;
        }

        return quest.Kind != QuestGoalKind.WorldBoss || _worldBossKills() >= quest.Count;
    }

    private void Pay(QuestDefinition quest)
    {
        _state.SpendOnSource(_profile.BountyTripSeconds);
        _ = _state.Wallet.TryCredit(CurrencyKind.Gold, quest.Gold, CurrencyReason.Quest, ++_state.Tick);
        foreach (QuestRewardItem reward in quest.Items)
        {
            if (_economy.Items.TryGetByCode(reward.Item, out ItemCatalogEntry? item))
            {
                _state.Stock.Obtain(item.Id, reward.Count);
            }
        }

        _power.Grant((ulong)quest.Xp);
    }
}
