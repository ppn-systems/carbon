// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;
using Carbon.Progression.Quests;

namespace Carbon.Application.World.Quests;

/// <summary>Takes the current quest; what the character already has counts at once. Call under the world lock.</summary>
internal sealed class QuestAcceptance(
    QuestRules rules,
    QuestJournal journal,
    QuestGoals goals,
    QuestHeadStart headStart,
    QuestStoredBest storedBest)
{
    /// <summary>Accepts the current quest. The chain must not be over.</summary>
    public void AcceptLocked(PlayerState state)
    {
        journal.Write(state, state.Quest.Accept(rules.Catalog));

        int index = state.Quest.Completed;
        QuestDefinition quest = rules.Catalog[index];
        if (headStart.IsDone(state, quest.Kind, rules.TargetOf(index)))
        {
            goals.AdvanceLocked(state, quest.Count);
        }

        goals.RefreshLocked(state);
        storedBest.ReadLocked(state);
    }
}
