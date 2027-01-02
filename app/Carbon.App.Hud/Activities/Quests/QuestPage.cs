// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.World.Activities.Runs;
using Carbon.App.Hud.Activities.Quests.Presentation;
using Carbon.App.Hud.ItemCells.Stage;
using Carbon.Progression.Quests;

namespace Carbon.App.Hud.Activities.Quests;

/// <summary>What the letter of one frame is about.</summary>
/// <param name="Quest">The quest that is read.</param>
/// <param name="Current">Whether it is the one the player is on, which has buttons.</param>
/// <param name="NpcNetworkId">The character the book was opened by talking to, else 0.</param>
/// <param name="PointerDown">Whether the pointer is held.</param>
/// <param name="AskingToSkip">Whether skipping waits for a second press.</param>
/// <param name="Style">The player's settings.</param>
/// <param name="FinishedSince">When the quest was handed in, while the finished letter stays; else <see langword="null"/>.</param>
/// <param name="Subject">What the stage shows.</param>
/// <param name="Speaker">The archetype that tells the quest, else 0.</param>
/// <param name="HeroLevel">The hero's level, or 0 when the progression config has not arrived.</param>
/// <param name="Ready">Whether the current quest can be handed in now.</param>
/// <param name="CanReplay">Whether a finished quest has a scene, or the ending, to read again.</param>
internal readonly record struct QuestPage(
    QuestDefinition Quest,
    bool Current,
    ulong NpcNetworkId,
    bool PointerDown,
    bool AskingToSkip,
    ThingStageStyle Style,
    float? FinishedSince,
    QuestSubject Subject,
    int Speaker,
    int HeroLevel = 0,
    bool Ready = false,
    bool CanReplay = false)
{
    /// <summary>The goal's progress to show: a finished quest is full, a talk quest counts only when it is handed in.</summary>
    public long Progress(IQuestSession quests) =>
        !this.Current ? QuestGoalRules.Needed(this.Quest)
        : this.Quest.Kind == QuestGoalKind.Talk || !quests.View.Accepted ? 0L
        : System.Math.Min(quests.View.Progress, this.Quest.Count);
}
