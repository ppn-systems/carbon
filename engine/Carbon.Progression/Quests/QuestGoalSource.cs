// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Progression.Quests;

/// <summary>Where the progress of a goal comes from.</summary>
public enum QuestGoalSource : byte
{
    /// <summary>Deeds reported where they succeed.</summary>
    Deeds,

    /// <summary>The number of the target item in the bag.</summary>
    Items,

    /// <summary>The character's level.</summary>
    Level,

    /// <summary>Nothing to count: the quest is handed in beside its NPC.</summary>
    HandIn,
}
