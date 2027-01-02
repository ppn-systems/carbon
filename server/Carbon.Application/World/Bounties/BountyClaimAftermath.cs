// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Globalization;
using Carbon.Application.World.Core.Combat;
using Carbon.Application.World.Deeds;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.WorldChat;
using Carbon.Contracts.Social.Notices;
using Carbon.Economy.Bounties;
using Carbon.Progression.Quests;

namespace Carbon.Application.World.Bounties;

/// <summary>
/// What a paid contract leaves behind: the line that names what it paid, the deed (ADR-108) and a character to save.
/// </summary>
internal sealed class BountyClaimAftermath(WorldChatService chat, PlayerDeeds deeds, ICharacterChanges changes)
{
    public void RecordLocked(PlayerState state, int gold, in BountyContractTemplate contract)
    {
        (string paid, int amount) = contract.RewardItemId != 0 && contract.RewardItemCount > 0
            ? ("ticket", contract.RewardItemCount)
            : contract.RewardDiamonds > 0 ? ("diamond", contract.RewardDiamonds) : ("gold", gold);
        chat.QueueSystemNoticeLocked(state.Session.ConnectionId, SystemNoticeKind.BountyClaimed, [paid, amount.ToString(CultureInfo.InvariantCulture)]);
        deeds.RecordDeed(state, AchievementDeed.BountyClaimed);
        deeds.RecordQuestDeed(state, PlayerDeed.Bounty, 0U);
        changes.MarkDirty(state, true);

        // ADR-175 D7: the wallet and the board are saved together, as a bag and the plot it was picked from are.
        changes.MarkExchanged(state);
    }
}
