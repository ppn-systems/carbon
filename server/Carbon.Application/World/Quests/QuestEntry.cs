// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;
using Carbon.Progression.Quests;

namespace Carbon.Application.World.Quests;

/// <summary>
/// Finds a character's place in the chain again as it enters a world, and tells it. The first quest is taken then
/// (ADR-107 D2). Call under the world lock.
/// </summary>
internal sealed class QuestEntry(
    QuestRules rules,
    QuestJournal journal,
    QuestAcceptance acceptance,
    QuestStoredBest storedBest) : IQuestArrival
{
    /// <summary>Places the quest by its saved id (ADR-121 D5) and tells the state.</summary>
    public void EnterLocked(PlayerState state)
    {
        CharacterQuest placed = state.Quest.FoundIn(rules.Catalog);
        if (placed != state.Quest)
        {
            journal.Keep(state, placed);
        }

        if (state.Quest is { Completed: 0, Accepted: false })
        {
            acceptance.AcceptLocked(state);
        }
        else
        {
            journal.Tell(state);
            storedBest.ReadLocked(state);
        }
    }
}
