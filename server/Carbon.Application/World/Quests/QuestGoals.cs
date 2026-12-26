// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;
using Carbon.Progression.Quests;

namespace Carbon.Application.World.Quests;

/// <summary>
/// Advances the accepted quest's goal from what the player does and from what the character already has. It pays nothing.
/// Call under the world lock.
/// </summary>
internal sealed class QuestGoals(
    QuestRules rules,
    QuestJournal journal,
    CharacterProgressionService progression,
    bool isRiftWorld)
{
    /// <summary>
    /// The single place a deed of a player is announced to the quests. It allocates nothing; another listener of the same
    /// deeds is added here.
    /// </summary>
    public void OnPlayerDeedLocked(PlayerState state, PlayerDeed deed, uint target, int count = 1)
    {
        // ADR-106 D6: nothing done inside a rift counts, except clearing its tier (ADR-121 D2).
        if (!this.IsOpen(state) || (isRiftWorld && deed != PlayerDeed.RiftTier))
        {
            return;
        }

        int index = state.Quest.Completed;
        QuestGoalKind kind = rules.Catalog[index].Kind;
        if (QuestGoalRules.Counts(kind, deed, target, rules.TargetOf(index), rules.IsBoss(target)))
        {
            this.AdvanceLocked(state, QuestGoalRules.ProgressAfter(kind, state.Quest.Progress, count));
        }
    }

    /// <summary>Goals read from the character itself: the items it carries and its level.</summary>
    public void RefreshLocked(PlayerState state)
    {
        if (!this.IsOpen(state))
        {
            return;
        }

        int index = state.Quest.Completed;
        QuestGoalSource source = QuestGoalRules.SourceOf(rules.Catalog[index].Kind);
        if (source == QuestGoalSource.Level)
        {
            this.AdvanceLocked(state, progression.Config.StagePower.GetEquivalentStage(state.Power));
        }
        else if (source == QuestGoalSource.Items)
        {
            this.AdvanceLocked(state, QuestGoalRules.Held(state.Inventory.Slots, rules.TargetOf(index)));
        }
    }

    /// <summary>Takes the goal to <paramref name="progress"/>: it only ever rises, and stops at the quest's count.</summary>
    public void AdvanceLocked(PlayerState state, long progress)
    {
        int index = state.Quest.Completed;
        CharacterQuest next = state.Quest.Advance(progress, rules.Catalog[index].Count, out bool ready);
        if (next == state.Quest)
        {
            return;
        }

        journal.Write(state, next);
        if (ready)
        {
            journal.TellReady(state, index);
        }
    }

    // Whether there is an accepted quest that may count now.
    private bool IsOpen(PlayerState state) =>
        state.Quest.Accepted && !state.IsCreative && !QuestChainRules.IsOver(rules.Catalog, state.Quest.Completed);
}
