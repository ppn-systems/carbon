// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Core.Combat;
using Carbon.Application.World.Players;
using Carbon.Application.World.Quests;
using Carbon.Progression.Achievements;
using Carbon.Progression.Quests;

namespace Carbon.Application.World.Deeds;

/// <summary>Counts what a player did, for achievements and quests. Call under the world lock.</summary>
internal sealed class PlayerDeeds(AchievementRecorder achievements, QuestGoals quests)
{
    public void RecordDeed(PlayerState state, AchievementDeed deed, uint subject = 0U, uint amount = 1U) =>
        achievements.OnAchievementDeedLocked(state, deed, subject, amount);

    public void RecordQuestDeed(PlayerState state, PlayerDeed deed, uint target, int count = 1) =>
        quests.OnPlayerDeedLocked(state, deed, target, count);

    /// <summary>Raises an achievement counter that keeps the highest value reached.</summary>
    public void ReachCounter(Guid characterId, AchievementCounter counter, uint value) =>
        achievements.Ledger?.Reach(characterId, counter, value);
}
