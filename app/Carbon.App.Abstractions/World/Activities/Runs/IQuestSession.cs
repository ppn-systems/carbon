// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Progression.Quests;

namespace Carbon.App.Abstractions.World.Activities.Runs;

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

    /// <summary>Accepts the current quest.</summary>
    bool TryAccept();

    /// <summary>Turns the finished quest in at the giver.</summary>
    /// <param name="npcNetworkId">The NPC the book was opened at, else 0.</param>
    /// <param name="answer">The option picked where the hand-in asks a choice, else 0.</param>
    bool TryTurnIn(ulong npcNetworkId, byte answer);

    /// <summary>Shows or hides the quest on the tracker.</summary>
    bool TryTrack(bool tracked);

    /// <summary>Skips the current quest.</summary>
    bool TrySkip();
}
