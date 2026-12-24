// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Progression.Quests;

namespace Carbon.Desktop.Abstractions.World.Quests;

/// <summary>What the client shows about the quest chain (ADR-107).</summary>
public interface IWorldQuestView
{
    /// <summary>Gets the player's place in the chain.</summary>
    QuestView Quest => default;

    /// <summary>Gets the quest chain of the server's config.</summary>
    QuestCatalog Quests => QuestCatalog.Embedded;

    /// <summary>Gets whether the accepted quest is turned in beside an NPC of <paramref name="archetypeId"/>.</summary>
    bool IsQuestGoalNpc(ushort archetypeId) => false;

    /// <summary>Gets where the accepted quest's unfinished goal is in this world, when that is known.</summary>
    bool TryGetQuestMarker(out QuestMarker marker)
    {
        marker = default;
        return false;
    }
}
