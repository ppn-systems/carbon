// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Progression.Quests;

namespace Carbon.Application.World.Quests;

/// <summary>A character's best tower floor and rift tier, read from whoever owns them, a clear not yet saved included.</summary>
internal interface IStoredBests
{
    /// <summary>Reads the best of a <see cref="QuestGoalKind.TowerFloor"/> or <see cref="QuestGoalKind.RiftTier"/> goal.</summary>
    /// <returns>Zero when there is none, or when it cannot be read now.</returns>
    Task<int> ReadBestAsync(QuestGoalKind kind, Guid characterId);
}
