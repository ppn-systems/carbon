// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Economy;
using Carbon.Application.World.Progression;
using Carbon.Application.World.Replication;
using Carbon.Application.World.WorldChat;
using Carbon.Contracts.Common;
using Carbon.Economy.Currency;
using Carbon.Items.Containers;
using Carbon.Progression.Quests;

namespace Carbon.Application.World.Quests;

/// <summary>
/// The reward of a quest, all or nothing: whether it fits is asked first, and paying it cannot fail. Call under the world
/// lock.
/// </summary>
internal sealed class QuestReward(
    QuestRules rules,
    WorldTables tables,
    RewardDelivery delivery,
    PowerAwardService power,
    PlayerUpdateReplicator updates,
    WorldChatService notices)
{

    /// <summary>Why the reward of quest <paramref name="index"/> cannot be taken now; a full wallet is told.</summary>
    /// <returns><see cref="OpStatus.Ok"/> when it fits.</returns>
    public OpStatus RefusalLocked(PlayerState state, int index)
    {
        QuestDefinition quest = rules.Catalog[index];
        if (!WalletRoom.Fits(state, quest.Gold, 0L))
        {
            WalletRoom.Tell(notices, state, quest.Gold, 0L);
            return OpStatus.Conflict;
        }

        Span<ItemSlot> items = stackalloc ItemSlot[rules.Catalog[index].Items.Count];
        this.Stacks(index, items);
        return delivery.CanTakeAll(state, items) ? OpStatus.Ok : OpStatus.InventoryFull;
    }

    /// <summary>Pays the reward of quest <paramref name="index"/>, which <see cref="RefusalLocked"/> found to fit.</summary>
    public void PayLocked(PlayerState state, int index)
    {
        QuestDefinition quest = rules.Catalog[index];
        Span<ItemSlot> items = stackalloc ItemSlot[quest.Items.Count];
        this.Stacks(index, items);
        _ = delivery.TryGiveAll(state, items);
        _ = delivery.TryPay(state, quest.Gold, 0L, CurrencyReason.Quest);
        power.GrantAsStated(state, (ulong)quest.Xp);
        updates.StageStats(state, leveledUp: state.HasLeveledUpPending);
    }

    // The items of the quest as new stacks.
    private void Stacks(int index, Span<ItemSlot> stacks)
    {
        QuestDefinition quest = rules.Catalog[index];
        for (int i = 0; i < stacks.Length; i++)
        {
            stacks[i] = tables.ItemRules.FreshStack(rules.RewardItemId(index, i), quest.Items[i].Count);
        }
    }
}
