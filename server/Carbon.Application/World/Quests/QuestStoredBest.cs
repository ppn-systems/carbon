// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Application.World.Players;
using Carbon.Progression.Quests;

namespace Carbon.Application.World.Quests;

/// <summary>Counts a tower floor or a rift tier the character reached before: the bests are read from their owners off the tick.</summary>
internal sealed class QuestStoredBest(
    Lock gate,
    PlayerRegistry players,
    QuestRules rules,
    QuestGoals goals,
    IStoredBests source)
{
    /// <summary>Gets or sets where a best floor or tier is read.</summary>
    public IStoredBests Source { get; set; } = source;

    /// <summary>Gets the last read of a stored tower or rift best.</summary>
    public Task LastRead { get; private set; } = Task.CompletedTask;

    /// <summary>Reads the best the accepted quest asks for, if it asks for one. Call under the world lock.</summary>
    public void ReadLocked(PlayerState state)
    {
        int index = state.Quest.Completed;
        if (!state.Quest.Accepted || state.IsCreative || QuestChainRules.IsOver(rules.Catalog, index))
        {
            return;
        }

        QuestDefinition quest = rules.Catalog[index];
        if (QuestGoalRules.HasStoredBest(quest.Kind))
        {
            Guid characterId = state.SourceCharacter.Id;
            this.LastRead = Task.Run(() => this.ApplyAsync(characterId, quest));
        }
    }

    private async Task ApplyAsync(Guid characterId, QuestDefinition quest)
    {
        int best = await this.Source.ReadBestAsync(quest.Kind, characterId).ConfigureAwait(false);
        lock (gate)
        {
            foreach (KeyValuePair<ulong, PlayerState> entry in players)
            {
                PlayerState state = entry.Value;
                if (state.SourceCharacter.Id == characterId && state.Quest.Accepted && state.Quest.QuestId == quest.Id)
                {
                    goals.AdvanceLocked(state, best);
                    return;
                }
            }
        }
    }
}
