// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Defence;
using Carbon.Application.World.Treasure;
using Carbon.Application.World.WorldChat;
using Carbon.Simulation.ECS;

namespace Carbon.Application.World.Monsters;

/// <summary>What a new monster is to the rest of the world. Call under the world lock.</summary>
internal sealed class SpawnedMonsterRules(BaseDefenceService defence, TreasureGuards treasureGuards, WorldChatService chat)
{
    public bool IsBattleMonster(Entity monster) => defence.IsBattleMonsterLocked(monster);

    public bool IsTreasureGuard(Entity monster) => treasureGuards.IsGuardLocked(monster);

    public void AnnounceBossSpawn(Vector2 position, string monsterId) => chat.QueueBossSpawnNoticeLocked(position, monsterId);
}
