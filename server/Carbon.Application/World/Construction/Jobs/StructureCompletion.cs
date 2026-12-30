// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Application.World.Core.Combat;
using Carbon.Application.World.Deeds;
using Carbon.Application.World.Players;
using Carbon.Application.World.Quests;
using Carbon.Application.World.Storage;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Structures;
using Carbon.Progression.Quests;

namespace Carbon.Application.World.Construction.Jobs;

/// <summary>What follows when a structure is finished. Call under the world lock.</summary>
internal sealed class StructureCompletion(
    ChestWindows chests,
    RecordBook records,
    PlayerRegistry players,
    AchievementRecorder achievements,
    QuestGoals quests)
{
    // The deed of building is the builder's; the quest goal is the owner's, who may be someone else.
    public void OnCompletedLocked(int tileX, int tileY, StructureKind kind, PlayerState? builder)
    {
        chests.OnStructureCompletedLocked(tileX, tileY, kind);
        if (builder is not null)
        {
            achievements.OnAchievementDeedLocked(builder, AchievementDeed.StructureBuilt, (uint)kind);
        }

        // A floor under a piece may be another's than the piece: the one that lay there before (ADR-192 D4).
        if (!records.TryGetRecord(tileX, tileY, out StructureRecord record))
        {
            return;
        }

        ulong owner = record.FloorBeneath == kind ? record.FloorOwnerId : record.OwnerId;
        foreach (KeyValuePair<ulong, PlayerState> player in players)
        {
            if (owner == StructureOwners.OwnerIdOf(player.Value.SourceCharacter.Id))
            {
                quests.OnPlayerDeedLocked(player.Value, PlayerDeed.Build, (uint)kind);
                return;
            }
        }
    }
}
