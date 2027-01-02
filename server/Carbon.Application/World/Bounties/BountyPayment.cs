// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Economy;
using Carbon.Application.World.Progression;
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
    SkillTrainingService training,
    TimeProvider time,
    BountyClaimAftermath aftermath)
{
    public OpStatus PayLocked(PlayerState state, int slot, in BountyContractTemplate contract)
    {
        // The claim is saved apart from the character, items or not (see AuthoritativeWorld.IsBagLocked).
        if (bags.IsBagLocked(state.Session.ConnectionId))
        {
            return OpStatus.Conflict;
        }

        // ADR-120: gold and diamonds are both asked before anything is taken.
        int gold = (int)Math.Min(contract.RewardGold, goldCap.Of(state.Power, slot));
        if (!WalletRoom.Fits(state, gold, contract.RewardDiamonds))
        {
            WalletRoom.Tell(chat, state, gold, contract.RewardDiamonds);
            return OpStatus.Conflict;
        }

        // The wallet was asked first, so this pays.
        _ = delivery.TryPay(state, gold, contract.RewardDiamonds, CurrencyReason.QuestReward);

        ItemRules rules = tables.ItemRules;
        if (contract.RewardItemId != 0 && contract.RewardItemCount > 0 && rules.Items.TryGet(contract.RewardItemId, out _))
        {
            ItemSlot reward = rules.FreshStack(contract.RewardItemId, contract.RewardItemCount);
            Span<ItemSlot> rest = stackalloc ItemSlot[1];
            _ = delivery.GiveWhatFits(state, new ReadOnlySpan<ItemSlot>(in reward), rest);
            if (!rest[0].IsEmpty)
            {
                drop.DropLocked(state, in rest[0]);
            }
        }

        int tickets = contract.RewardItemId != 0 ? contract.RewardItemCount : 0;
        (int minutes, bool done) = this.ShortenTrainingLocked(state, contract.TrainingTrimMinutes);
        aftermath.RecordLocked(state, new BountyPaid(gold, contract.RewardDiamonds, tickets, minutes, done));
        return OpStatus.Ok;
    }

    // ADR-224 D4: without a skill in training there is nothing to shorten and nothing is kept.
    private (int Minutes, bool Done) ShortenTrainingLocked(PlayerState state, int minutes)
    {
        if (minutes <= 0 || !state.Progression.IsTrainingSkill)
        {
            return (0, false);
        }

        _ = training.TryShortenSkillTraining(state, minutes * 60L, time.GetUtcNow().ToUnixTimeMilliseconds());
        return (minutes, !state.Progression.IsTrainingSkill);
    }
}
