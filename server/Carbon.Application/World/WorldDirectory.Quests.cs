// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Application.World.Quests;
using Carbon.Progression.Quests;

namespace Carbon.Application.World;

/// <summary>Quests of every world read the bests from the tower and rift worlds, which own them (ADR-121 D2).</summary>
public sealed partial class WorldDirectory : IStoredBests
{
    Task<int> IStoredBests.ReadBestAsync(QuestGoalKind kind, Guid characterId)
    {
        StoredBests? owner = (kind == QuestGoalKind.TowerFloor ? _towerWorld : _riftWorld)?.Features.StoredBests;
        return owner?.ReadBestAsync(kind, characterId) ?? Task.FromResult(0);
    }
}
