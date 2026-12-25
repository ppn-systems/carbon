// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Application.World.WorldChat;
using Carbon.Contracts.Common;
using Carbon.Economy.Currency;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Progression.Quests;

namespace Carbon.Application.World.Quests;

/// <summary>
/// The reward of a quest, all or nothing: whether it fits is asked first, and paying it cannot fail. Call under the world
/// lock.
/// </summary>
internal sealed class QuestReward(
    QuestRules rules,
    WorldTables tables,
    OutboundTickBuffer outbound,
    IWorldClock clock,
    PowerAwardService power,
    PlayerUpdateReplicator updates,
    WorldChatService notices)
{
    private readonly List<(ushort SlotIndex, ItemSlot Slot)> _changedSlots = new(8);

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

        int bagLimit = BagLimit(state);
        Span<ItemSlot> draftBuffer = stackalloc ItemSlot[bagLimit];
        InventoryDraft draft = InventoryDraft.Begin(state.Inventory, draftBuffer, bagLimit);
        return this.Fill(in draft, index) ? OpStatus.Ok : OpStatus.InventoryFull;
    }

    /// <summary>Pays the reward of quest <paramref name="index"/>, which <see cref="RefusalLocked"/> found to fit.</summary>
    public void PayLocked(PlayerState state, int index)
    {
        QuestDefinition quest = rules.Catalog[index];
        ulong connectionId = state.Session.ConnectionId;
        Span<ItemSlot> before = stackalloc ItemSlot[state.Inventory.Capacity];
        state.Inventory.Slots.CopyTo(before);
        int bagLimit = BagLimit(state);
        Span<ItemSlot> draftBuffer = stackalloc ItemSlot[bagLimit];
        InventoryDraft draft = InventoryDraft.Begin(state.Inventory, draftBuffer, bagLimit);
        _ = this.Fill(in draft, index);
        draft.CommitTo(state.Inventory);
        _changedSlots.Clear();
        InventorySlotRules.CollectModifiedSlots(before, state.Inventory.Slots, _changedSlots);
        outbound.StageSlotChanges(connectionId, _changedSlots);
        if (quest.Gold > 0L)
        {
            _ = state.Wallet.TryCredit(CurrencyKind.Gold, quest.Gold, CurrencyReason.Quest, clock.CurrentTick);
            outbound.Pending.WalletSyncs.Add(new OutboundWalletSync(connectionId, state.Wallet.Gold, state.Wallet.Diamonds, state.Wallet.Sequence));
        }

        power.Grant(state, (ulong)quest.Xp);
        updates.StageStats(state, leveledUp: state.HasLeveledUpPending);
    }

    private static int BagLimit(PlayerState state) => Math.Min(PlayerInventoryLayout.BagLimit, state.Inventory.Capacity);

    // Adds the items of the quest to the draft; false when one does not fit.
    private bool Fill(in InventoryDraft draft, int index)
    {
        QuestDefinition quest = rules.Catalog[index];
        for (int i = 0; i < quest.Items.Count; i++)
        {
            uint itemId = rules.RewardItemId(index, i);
            float durability = tables.ItemRules.Items.TryGet(itemId, out ItemArchetype? item) ? item.MaxDurability : 0f;
            ItemSlot reward = new(itemId, (ushort)quest.Items[i].Count, 0, durability);
            if (draft.Add(in reward, tables.ItemRules.GetMaxStackSize(itemId)) != 0)
            {
                return false;
            }
        }

        return true;
    }
}
