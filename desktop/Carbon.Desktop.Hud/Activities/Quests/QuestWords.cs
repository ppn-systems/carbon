// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Catalog;
using Carbon.Progression.Quests;

namespace Carbon.Desktop.Hud.Activities.Quests;

/// <summary>
/// Which words of a quest this world shows. A world with a horn that calls a boss, a singleplayer one, names it in the boss
/// quest (ADR-201).
/// </summary>
internal static class QuestWords
{
    /// <summary>Gets whether <paramref name="quest"/> is worded for a world where a horn calls its boss.</summary>
    public static bool NamesHorn(QuestDefinition quest, ItemRules rules) => quest.Kind == QuestGoalKind.WorldBoss && rules.HasBossHorn;

    public static string GoalKey(string questId, bool namesHorn) => "quest." + questId + (namesHorn ? ".goal_horn" : ".goal");

    public static string TextKey(string questId, bool namesHorn) => "quest." + questId + (namesHorn ? ".text_horn" : ".text");
}
