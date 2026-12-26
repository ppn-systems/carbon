// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Entities;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning.Config;
using Carbon.Items.Enhancement;
using Carbon.Progression.Characters;
using Carbon.Progression.Config;

namespace Carbon.BalanceSim;

/// <summary>
/// The play time between two Power thresholds above the kill-by-kill run: a hero in a maxed top kit, half way between
/// them, farms the monsters of the spawn tables that live at the stage half way between them, paid as every kill is
/// (<see cref="KillPower"/>).
/// </summary>
internal sealed class EndgamePace(BalanceContent content, BalanceProfile profile, CombatModel combat, BuildSearch search, KillPower killPower, int topGearTier)
{
    /// <summary>Gets the hours from <paramref name="fromPower"/> to <paramref name="toPower"/>.</summary>
    /// <param name="fromPower">Power at the start.</param>
    /// <param name="toPower">Power to reach.</param>
    /// <returns>Play hours.</returns>
    public double Hours(ulong fromPower, ulong toPower)
    {
        IReadOnlyList<EndgameEncounter> encounters = this.Encounters(fromPower, toPower);
        double powerPerSecondSum = 0d;
        foreach (EndgameEncounter encounter in encounters)
        {
            powerPerSecondSum += ((1d - profile.NightShare) * encounter.Day.Power / encounter.Day.Seconds) +
                (profile.NightShare * encounter.Night.Power / encounter.Night.Seconds);
        }

        double meanPowerPerHour = encounters.Count == 0 ? 1d : Math.Max(1d, powerPerSecondSum / encounters.Count * 3600d);
        return (toPower - fromPower) / meanPowerPerHour;
    }

    /// <summary>Gets the kills the hours from <paramref name="fromPower"/> to <paramref name="toPower"/> are counted on.</summary>
    /// <param name="fromPower">Power at the start.</param>
    /// <param name="toPower">Power to reach.</param>
    /// <returns>One encounter per spawn table entry alive at the sampled stage.</returns>
    public IReadOnlyList<EndgameEncounter> Encounters(ulong fromPower, ulong toPower)
    {
        ProgressionConfig progression = content.Progression;
        int startStage = Math.Max(1, progression.StagePower.GetEquivalentStage(fromPower));
        int endStage = Math.Max(startStage, progression.StagePower.GetEquivalentStage(toPower));
        int sampleStage = (startStage + endStage) / 2;
        ulong samplePower = fromPower + ((toPower - fromPower) / 2UL);

        CharacterLoadout hero = search.Dress(topGearTier, sampleStage, ItemEnhancementPolicy.MaxUpgradeLevel, enchant: true, explicitPower: samplePower);
        DerivedCharacterStats stats = combat.Stats(hero);
        int heroStage = progression.StagePower.GetEquivalentStage(samplePower);
        MonsterCatalog catalog = content.Creatures.Catalog;

        List<EndgameEncounter> encounters = [];
        foreach (SpawnTable table in content.Creatures.Spawning.SpawnTables)
        {
            foreach (SpawnTableEntry entry in table.Entries)
            {
                MonsterDefinition def = catalog.GetDefinition(catalog.GetIndex(entry.Monster));
                if (def.IsSpawnableAt(sampleStage))
                {
                    encounters.Add(new EndgameEncounter(
                        this.Kill(def, hero, in stats, sampleStage, heroStage, MonsterRank.Normal, isNight: false),
                        this.Kill(def, hero, in stats, sampleStage, heroStage, MonsterRank.Elite, isNight: true)));
                }
            }
        }

        return encounters;
    }

    private EndgameKill Kill(
        MonsterDefinition def,
        CharacterLoadout hero,
        in DerivedCharacterStats stats,
        int stage,
        int heroStage,
        MonsterRank rank,
        bool isNight)
    {
        ScaledMonsterStats monster = combat.Monster(def, stage, isNight, rank);
        double seconds = (combat.TimeToKill(hero, in stats, def, in monster) + profile.SecondsBetweenKills) / profile.CombatShare;
        ulong power = killPower.Of(in monster, rank, isNight, heroStage);
        return new EndgameKill(monster, rank, isNight, heroStage, power, seconds);
    }
}
