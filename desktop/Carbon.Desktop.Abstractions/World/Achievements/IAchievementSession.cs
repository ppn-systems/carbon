// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Progression.Achievements;

namespace Carbon.Desktop.Abstractions.World.Achievements;

/// <summary>Sends achievement intents and hands the HUD what was just earned (ADR-108).</summary>
public interface IAchievementSession
{
    /// <summary>Asks the server for the current progress.</summary>
    void RefreshAchievements();

    /// <summary>Asks to show a title; empty shows the realm title again.</summary>
    void SelectTitle(string titleId);

    /// <summary>Takes the next earned achievement waiting for its banner.</summary>
    bool TryTakeEarnedAchievement(out string achievementId);

    /// <summary>Gets the counters, the earned achievements and the worn title.</summary>
    AchievementView View { get; }

    /// <summary>Gets the achievements the config names.</summary>
    AchievementCatalog Catalog { get; }

    /// <summary>Gets the title another player wears.</summary>
    /// <param name="playerName">The player.</param>
    /// <returns>The title, or an empty string.</returns>
    string GetTitle(string playerName);
}
