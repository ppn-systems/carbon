// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.App.Hud.Activities.Quests.Story;

/// <summary>Why the book tells a story instead of showing a letter.</summary>
internal enum QuestStoryOccasion : byte
{
    /// <summary>A quest is being handed in: its scene, then its question, and nothing is sent before both are done.</summary>
    HandIn,

    /// <summary>A scene is read: the opening, the ending, or one of a finished quest.</summary>
    Reading,
}
