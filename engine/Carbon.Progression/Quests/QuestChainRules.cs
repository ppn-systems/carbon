// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Progression.Quests;

/// <summary>What may be done about the current quest (ADR-107, ADR-121 D3), asked by the server and the client.</summary>
public static class QuestChainRules
{
    /// <summary>Whether every quest of the chain is turned in or passed over.</summary>
    public static bool IsOver(QuestCatalog chain, int completed)
    {
        ArgumentNullException.ThrowIfNull(chain);
        return completed >= chain.Count;
    }

    /// <summary>Whether the current quest may be accepted.</summary>
    public static QuestVerdict MayAccept(QuestCatalog chain, in CharacterQuest quest) =>
        IsOver(chain, quest.Completed) ? QuestVerdict.ChainOver
        : quest.Accepted ? QuestVerdict.AlreadyAccepted
        : QuestVerdict.Allowed;

    /// <summary>Whether the current quest may be turned in.</summary>
    /// <param name="chain">The chain.</param>
    /// <param name="quest">The character's place in it.</param>
    /// <param name="besideNpc">Whether the character talked to is the one a talk quest names.</param>
    public static QuestVerdict MayTurnIn(QuestCatalog chain, in CharacterQuest quest, bool besideNpc)
    {
        if (IsOver(chain, quest.Completed) || !quest.Accepted)
        {
            return QuestVerdict.NotAccepted;
        }

        QuestDefinition current = chain[quest.Completed];
        return QuestGoalRules.IsMet(current, quest.Progress, besideNpc) ? QuestVerdict.Allowed
            : current.Kind == QuestGoalKind.Talk ? QuestVerdict.NotBesideNpc
            : QuestVerdict.GoalNotMet;
    }

    /// <summary>Whether the current quest may be passed over, accepted or not.</summary>
    public static QuestVerdict MaySkip(QuestCatalog chain, in CharacterQuest quest) =>
        IsOver(chain, quest.Completed) ? QuestVerdict.ChainOver
        : chain[quest.Completed].CanSkip ? QuestVerdict.Allowed
        : QuestVerdict.NotSkippable;
}
