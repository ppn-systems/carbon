// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.AI.Components;
using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;
using Carbon.Application.World.StatusEffects;
using Carbon.Contracts.Entities;
using Carbon.Creatures;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Economy.WorldBoss;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.WorldBoss;

/// <summary>Puts the announced boss into the world, as strong as the players present are far. Call under the world lock.</summary>
internal sealed class WorldBossRaise(
    PlayerRegistry players,
    WorldSimulation simulation,
    CreatureSystems creatures,
    MonsterCatalog creatureCatalog,
    StatusEffectService statusEffects,
    CharacterProgressionService progression,
    WorldBossFight fight)
{
    public void RaiseLocked(WorldBossTable table)
    {
        WorldBossDocument settings = table.Settings;
        ushort index = creatureCatalog.GetIndex(fight.Monster);
        MonsterDefinition def = creatureCatalog.GetDefinition(index);

        Span<int> stages = stackalloc int[Math.Min(players.Count, 512)];
        int count = 0;
        foreach (KeyValuePair<ulong, PlayerState> pair in players)
        {
            if (count < stages.Length)
            {
                stages[count++] = progression.Config.StagePower.GetEquivalentStage(pair.Value.Power);
            }
        }

        int level = WorldBossRules.Level(stages[..count], settings.MinLevel, settings.MaxLevel);
        ScaledMonsterStats stats = creatures.Spawner.Scaling.ComputeAtLevel(level, 0, isNight: false, def);
        float lairHealth = stats.MaxHealth;
        stats = stats with { MaxHealth = WorldBossRules.MaxHealth(settings, lairHealth, 1) };
        MonsterBirth birth = new(index, fight.Spot, stats, WorldLayers.Monster, WorldLayers.Player) { Rank = MonsterRank.Boss, IsSeen = true };
        Entity boss = MonsterFactory.Spawn(simulation, creatureCatalog, in birth);

        // ADR-102 D7: it never walks home healing, and the leash is checked every tick.
        AiBrainComponent brain = simulation.Entities.GetComponent<AiBrainComponent>(boss);
        simulation.Entities.SetComponent(boss, brain with { LeashRadius = settings.LeashTiles * fight.TileSize, Marches = true });
        statusEffects.Attach(boss).PercentHealthBase = lairHealth;
        fight.Raise(boss, level, lairHealth, stats.MaxHealth, settings.DurationSeconds);
    }
}
