// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using Carbon.Application.World.Core.Combat;
using Carbon.Application.World.Deeds;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.Progression;
using Carbon.Application.World.WorldChat;
using Carbon.Contracts.Social.Notices;
using Carbon.Economy.Bounties;
using Carbon.Progression.Quests;

namespace Carbon.Application.World.Bounties;

/// <summary>
/// What a paid contract leaves behind: the shortened training (ADR-224 D4), the line that names all it paid, the deed
/// (ADR-108) and a character to save.
/// </summary>
internal sealed class BountyClaimAftermath(
    WorldChatService chat, PlayerDeeds deeds, ICharacterChanges changes, SkillTrainingService training, TimeProvider time)
{
    // The arguments of the line: gold, diamonds, tickets and the training, which is the minutes taken off it or "done".
    public void RecordLocked(PlayerState state, int gold, int tickets, in BountyContractTemplate contract)
    {
        string lesson = this.ShortenTrainingLocked(state, contract.TrainingTrimMinutes);
        chat.QueueSystemNoticeLocked(state.Session.ConnectionId, SystemNoticeKind.BountyClaimed,
            [Number(gold), Number(contract.RewardDiamonds), Number(tickets), lesson]);
        deeds.RecordDeed(state, AchievementDeed.BountyClaimed);
        deeds.RecordQuestDeed(state, PlayerDeed.Bounty, 0U);
        changes.MarkDirty(state, true);

        // ADR-175 D7: the wallet and the board are saved together, as a bag and the plot it was picked from are.
        changes.MarkExchanged(state);
    }

    // Without a skill in training there is nothing to shorten and nothing is kept.
    private string ShortenTrainingLocked(PlayerState state, int minutes)
    {
        if (minutes <= 0 || !state.Progression.IsTrainingSkill)
        {
            return Number(0);
        }

        _ = training.TryShortenSkillTraining(state, minutes * 60L, time.GetUtcNow().ToUnixTimeMilliseconds());
        return state.Progression.IsTrainingSkill ? Number(minutes) : "done";
    }

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
}
