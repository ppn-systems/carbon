// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Defence;
using Carbon.Application.World.Treasure.Hunts;
using Carbon.Application.World.WorldBoss;
using Carbon.Application.World.WorldChat;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures.Definitions;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Monsters;

/// <summary>What a new monster is to the rest of the world. Call under the world lock.</summary>
internal sealed class SpawnedMonsterRules(
    WorldSimulation simulation,
    RaidMonsters raids,
    TreasureGuards treasureGuards,
    WorldBossFight eventBoss,
    WorldChatService chat,
    bool isArenaWorld)
{
    /// <summary>A monster of a raid or the event boss: it wears no gear and pays nothing on the ordinary path (ADR-102).</summary>
    public bool IsBattleMonster(Entity monster) => raids.IsBattleMonster(monster) || eventBoss.IsEventBoss(monster);

    /// <summary>Whether its attacks may call others: not those of a battle or a treasure.</summary>
    public bool MayCallHelp(Entity monster) => !this.IsBattleMonster(monster) && !treasureGuards.IsGuardLocked(monster);

    /// <summary>
    /// Whether it is an ordinary monster of the open world. Battle monsters, the event boss, bosses, arena monsters and
    /// treasure guards are not, and think on every tick (ADR-112 D3).
    /// </summary>
    public bool IsOrdinary(Entity monster, MonsterRank rank, MonsterDefinition definition) =>
        !this.IsBattleMonster(monster) && !isArenaWorld && rank != MonsterRank.Boss && !definition.IsBoss &&
        !treasureGuards.IsGuardLocked(monster);

    /// <summary>Tells the players near a new boss of the open world; the event boss has its own announcement.</summary>
    public void AnnounceBoss(Entity monster, MonsterRank rank, string monsterId)
    {
        if (rank == MonsterRank.Boss && !eventBoss.IsEventBoss(monster) && !isArenaWorld && simulation.Entities.HasTransform(monster))
        {
            chat.QueueBossSpawnNoticeLocked(simulation.Entities.GetTransform(monster).Position, monsterId);
        }
    }
}
