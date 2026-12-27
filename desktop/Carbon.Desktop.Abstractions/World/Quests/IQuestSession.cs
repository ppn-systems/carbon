// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Quests;
using Carbon.Progression.Quests;

namespace Carbon.Desktop.Abstractions.World.Quests;

/// <summary>The quest chain of the character.</summary>
public interface IQuestSession
{
    /// <summary>Gets the quest as the server last described it.</summary>
    QuestView View { get; }

    /// <summary>Gets the quests the config names.</summary>
    QuestCatalog Catalog { get; }

    /// <summary>Gets whether the current quest asks to talk to this kind of NPC.</summary>
    /// <param name="archetypeId">The NPC.</param>
    bool IsGoalNpc(ushort archetypeId);

    /// <summary>Finds where the current quest is done, seen from the player.</summary>
    /// <param name="marker">The place.</param>
    /// <returns><see langword="false"/> when there is no place to show.</returns>
    bool TryGetMarker(out QuestMarker marker);

    /// <summary>Asks the server for a step of the quest.</summary>
    /// <param name="action">The step.</param>
    /// <param name="npcNetworkId">The NPC it is asked of.</param>
    /// <param name="tracked">Whether the quest is tracked on the screen.</param>
    /// <returns><see langword="false"/> when the request could not be sent.</returns>
    bool TrySend(QuestAction action, ulong npcNetworkId, bool tracked);
}
