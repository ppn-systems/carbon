// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Arenas;
using Carbon.Application.World.Deeds;
using Carbon.Application.World.Players;
using Carbon.Progression.Achievements;
using Carbon.Progression.Quests;

namespace Carbon.Application.World.Tower;

/// <summary>What a cleared floor counts for. Call under the tower world's lock.</summary>
internal sealed class TowerFloorClears(TowerLedger ledger, ArenaGrounds grounds, PlayerDeeds deeds, PlayerRegistry players)
{
    public void Record(TowerRun run)
    {
        ledger.NoteTowerBest(run.CharacterId, run.Floor);
        grounds.RequestProgressSave();
        deeds.ReachCounter(run.CharacterId, AchievementCounter.TowerFloor, (uint)Math.Max(0, run.Floor));
        if (players.TryGetByConnection(run.ConnectionId, out PlayerState? climber))
        {
            deeds.RecordQuestDeed(climber, PlayerDeed.TowerFloor, 0U, run.Floor);
        }
    }
}
