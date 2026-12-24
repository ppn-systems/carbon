// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Progression.Achievements;
using System;
using Carbon.Application.World.Players;
using Carbon.Application.World.Quests;

namespace Carbon.Application.World.Hosting;

/// <summary>Counts what a player did, for achievements and quests. Call under the world lock.</summary>
internal interface IPlayerDeeds
{
    void RecordDeed(PlayerState state, AchievementDeed deed, uint subject = 0U, uint amount = 1U);

    void RecordQuestDeed(PlayerState state, PlayerDeed deed, uint target, int count = 1);

    /// <summary>Raises an achievement counter that keeps the highest value reached.</summary>
    void ReachCounter(Guid characterId, AchievementCounter counter, uint value);
}
