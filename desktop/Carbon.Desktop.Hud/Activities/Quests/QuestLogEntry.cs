// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Activities.Quests;

/// <summary>One line of the quest list: a chapter caption when <see cref="Quest"/> is -1, else a quest.</summary>
internal readonly record struct QuestLogEntry(int Quest, string TextKey)
{
    public bool IsCaption => this.Quest < 0;
}
