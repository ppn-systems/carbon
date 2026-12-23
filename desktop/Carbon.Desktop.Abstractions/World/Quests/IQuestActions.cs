// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items;

namespace Carbon.Desktop.Abstractions.World.Quests;

/// <summary>Quest requests to the server (ADR-107 D7).</summary>
public interface IQuestActions
{
    /// <summary>Sends a quest request; returns <see langword="false"/> when the session cannot send.</summary>
    /// <param name="action">What is asked for.</param>
    /// <param name="npcNetworkId">The NPC talked to, or 0.</param>
    /// <param name="tracked">For <see cref="QuestAction.Track"/>: show the tracker line.</param>
    bool TrySendQuestCommand(QuestAction action, ulong npcNetworkId, bool tracked) => false;
}
