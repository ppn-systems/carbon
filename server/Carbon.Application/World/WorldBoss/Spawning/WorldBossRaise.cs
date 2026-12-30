// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.AI.Components;
using Carbon.Application.World.Core;
using Carbon.Application.World.StatusEffects;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Economy.WorldBoss;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.WorldBoss.Spawning;

/// <summary>Puts the announced boss into the world, as strong as the players present are far. Call under the world lock.</summary>
internal sealed class WorldBossRaise(
    WorldBossLevel levels,
    WorldSimulation simulation,
    CreatureSystems creatures,
    MonsterCatalog creatureCatalog,
    StatusEffectService statusEffects,
    WorldBossFight fight,
    float tileSize)
{
    public void RaiseLocked(WorldBossTable table)
    {
        WorldBossDocument settings = table.Settings;
        ushort index = creatureCatalog.GetIndex(fight.Monster);
        MonsterDefinition def = creatureCatalog.GetDefinition(index);

        int level = levels.ForPlayersLocked(settings);
        ScaledMonsterStats stats = creatures.Spawner.Scaling.ComputeAtLevel(level, 0, isNight: false, def);
        float lairHealth = stats.MaxHealth;
        stats = stats with { MaxHealth = WorldBossRules.MaxHealth(settings, lairHealth, 1, fight.IsAlone) };
        MonsterBirth birth = new(index, fight.Spot, stats, WorldLayers.Monster, WorldLayers.Player) { Rank = MonsterRank.Boss, IsSeen = true };
        Entity boss = MonsterFactory.Spawn(simulation, creatureCatalog, in birth);

        // ADR-102 D7: it never walks home healing, and the leash is checked every tick.
        AiBrainComponent brain = simulation.Entities.GetComponent<AiBrainComponent>(boss);
        simulation.Entities.SetComponent(boss, brain with { LeashRadius = settings.LeashTiles * tileSize, Marches = true });
        statusEffects.Attach(boss).PercentHealthBase = lairHealth * creatureCatalog.Toughness.Health;
        float toughness = creatureCatalog.Toughness.Health;
        fight.Raise(boss, level, lairHealth * toughness, stats.MaxHealth * toughness, settings.DurationSeconds);
    }
}
