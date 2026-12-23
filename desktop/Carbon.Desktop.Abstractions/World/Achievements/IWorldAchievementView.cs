// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Progression.Achievements;

namespace Carbon.Desktop.Abstractions.World.Achievements;

/// <summary>Read side of achievements and titles (ADR-108).</summary>
public interface IWorldAchievementView
{
    /// <summary>Gets the local player's progress.</summary>
    AchievementView Achievements => AchievementView.Empty;

    /// <summary>Gets the server's achievement list.</summary>
    AchievementCatalog AchievementCatalog => AchievementCatalog.Embedded;

    /// <summary>Gets the title id a player shows, or empty.</summary>
    /// <param name="playerName">Character name.</param>
    string GetPlayerTitle(string playerName) => string.Empty;
}
