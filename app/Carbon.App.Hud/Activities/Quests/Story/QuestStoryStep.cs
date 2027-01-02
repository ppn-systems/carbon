// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.App.Hud.Activities.Quests.Story;

/// <summary>What the book shows in place of a letter.</summary>
internal enum QuestStoryStep : byte
{
    /// <summary>The letter.</summary>
    None,

    /// <summary>A page of a scene.</summary>
    Scene,

    /// <summary>The question of a choice.</summary>
    Question,
}
