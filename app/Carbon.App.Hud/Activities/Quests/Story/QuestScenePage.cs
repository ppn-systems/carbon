// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.App.Hud.Activities.Quests.Story;

/// <summary>One page of a scene.</summary>
/// <param name="TextKey">The key of its words, already picked for the character's answers.</param>
/// <param name="Speaker">The archetype of the one who says it, or 0 when nobody does.</param>
internal readonly record struct QuestScenePage(string TextKey, int Speaker);
