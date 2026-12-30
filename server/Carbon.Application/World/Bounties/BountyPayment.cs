// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Economy;
using Carbon.Application.World.WorldChat;
using Carbon.Contracts.Common;
using Carbon.Economy.Bounties;
using Carbon.Economy.Currency;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;

namespace Carbon.Application.World.Bounties;

/// <summary>Pays one completed contract, or says why it cannot. Call under the world lock.</summary>
internal sealed class BountyPayment(
    RewardDelivery delivery,
    WorldTables tables,
    BountyGoldCap goldCap,
    WorldChatService chat,
    BagLocks bags,
    BountyRewardDrop drop,
    BountyClaimAftermath aftermath)
{
    public OpStatus PayLocked(PlayerState state, in BountyContractTemplate contract)
    {
        // The claim is saved apart from the character, items or not (see AuthoritativeWorld.IsBagLocked).
        if (bags.IsBagLocked(state.Session.ConnectionId))
        {
            return OpStatus.Conflict;
        }

        // ADR-195: a hero below MinTicketStage claiming a ticket-rolled contract receives capped gold instead.
        BountyContractTemplate effective = contract;
        if (effective.RewardItemId != 0 && effective.RewardItemCount > 0 && !goldCap.AllowsTickets(state.Power))
        {
            effective = effective with
            {
                RewardGold = effective.TicketFallbackGold,
                RewardItemId = 0,
                RewardItemCount = 0,
            };
        }

        // ADR-120: gold and diamonds are both asked before anything is taken.
        int gold = (int)Math.Min(effective.RewardGold, goldCap.Of(state.Power));
        if (!WalletRoom.Fits(state, gold, effective.RewardDiamonds))
        {
            WalletRoom.Tell(chat, state, gold, effective.RewardDiamonds);
            return OpStatus.Conflict;
        }

        // The wallet was asked first, so this pays.
        _ = delivery.TryPay(state, gold, effective.RewardDiamonds, CurrencyReason.QuestReward);

        ItemRules rules = tables.ItemRules;
        if (effective.RewardItemId != 0 && effective.RewardItemCount > 0 && rules.Items.TryGet(effective.RewardItemId, out _))
        {
            ItemSlot reward = rules.FreshStack(effective.RewardItemId, effective.RewardItemCount);
            Span<ItemSlot> rest = stackalloc ItemSlot[1];
            _ = delivery.GiveWhatFits(state, new ReadOnlySpan<ItemSlot>(in reward), rest);
            if (!rest[0].IsEmpty)
            {
                drop.DropLocked(state, in rest[0]);
            }
        }

        aftermath.RecordLocked(state, gold, in effective);
        return OpStatus.Ok;
    }
}
