// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Simulation.ECS;

namespace Carbon.Application.World.Hosting;

/// <summary>What the world's own rules say about a monster that has just appeared. Call under the world lock.</summary>
internal interface ISpawnedMonsterRules
{
    /// <summary>Gets whether the monster fights in a base defence battle.</summary>
    bool IsBattleMonster(Entity monster);

    /// <summary>Gets whether the monster guards a treasure.</summary>
    bool IsTreasureGuard(Entity monster);

    /// <summary>Tells the players near a boss that it has appeared.</summary>
    void AnnounceBossSpawn(Vector2 position, string monsterId);
}
