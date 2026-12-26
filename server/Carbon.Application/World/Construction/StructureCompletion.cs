// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Application.World.Deeds;
using Carbon.Application.World.Players;
using Carbon.Application.World.Quests;
using Carbon.Application.World.Storage;
using Carbon.Maps.Building.Structures;
using Carbon.Progression.Quests;

namespace Carbon.Application.World.Construction;

/// <summary>What follows when a structure is finished.</summary>
internal sealed class StructureCompletion(
    ChestService chests,
    BuildingService building,
    ConstructionService construction,
    PlayerRegistry players,
    AchievementRecorder achievements,
    QuestGoals quests)
{
    // Construction reports no builder: the finished structure's owner is the player who did it.
    public void OnCompletedLocked(int tileX, int tileY, StructureKind kind)
    {
        chests.OnStructureCompletedLocked(tileX, tileY, kind);
        if (building.CurrentBuilder is { } builder)
        {
            achievements.OnAchievementDeedLocked(builder, AchievementDeed.StructureBuilt, (uint)kind);
        }

        foreach (KeyValuePair<ulong, PlayerState> player in players)
        {
            if (construction.IsOwnedBy(tileX, tileY, StructureOwners.OwnerIdOf(player.Value.SourceCharacter.Id)))
            {
                quests.OnPlayerDeedLocked(player.Value, PlayerDeed.Build, (uint)kind);
                return;
            }
        }
    }
}
