// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Persistence;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Application.World.WorldChat;
using Carbon.Contracts.Social;
using Carbon.Progression.Quests;

namespace Carbon.Application.World.Quests;

/// <summary>Writes a change of a character's quest, so that the client is told and the row is saved. Call under the world lock.</summary>
internal sealed class QuestJournal(
    OutboundTickBuffer outbound,
    CharacterPersistenceService persistence,
    WorldChatService notices,
    QuestRules rules)
{
    /// <summary>Takes the quest to <paramref name="next"/>: the client is told and the character is saved.</summary>
    public void Write(PlayerState state, CharacterQuest next)
    {
        state.Quest = next;
        this.Tell(state);
        persistence.MarkDirty(state, inventoryChanged: false);
    }

    /// <summary>Takes the quest to <paramref name="next"/> without telling yet, for an entry that tells afterwards.</summary>
    public void Keep(PlayerState state, CharacterQuest next)
    {
        state.Quest = next;
        persistence.MarkDirty(state, inventoryChanged: false);
    }

    /// <summary>Queues the status of the quest.</summary>
    public void Tell(PlayerState state) =>
        outbound.Pending.QuestStatuses.Add(new OutboundQuestStatus(state.Session.ConnectionId, state.Quest));

    /// <summary>Tells the player the goal of quest <paramref name="index"/> is met.</summary>
    public void TellReady(PlayerState state, int index) => this.Notice(state, SystemNoticeKind.QuestReady, index);

    /// <summary>Tells the player quest <paramref name="index"/> is turned in.</summary>
    public void TellCompleted(PlayerState state, int index) => this.Notice(state, SystemNoticeKind.QuestCompleted, index);

    private void Notice(PlayerState state, SystemNoticeKind kind, int index) =>
        notices.QueueSystemNoticeLocked(state.Session.ConnectionId, kind, rules.NoticeArgs(index));
}
