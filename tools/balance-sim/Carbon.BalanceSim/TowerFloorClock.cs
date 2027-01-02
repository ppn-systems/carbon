// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Economy.Tower;
using Carbon.Items.Tower;
using Carbon.Progression.Characters;

namespace Carbon.BalanceSim;

/// <summary>How long a hero needs for a floor of the challenge tower (ADR-225); the one rule for "cleared in time".</summary>
internal sealed class TowerFloorClock(BalanceContent content, CombatModel combat)
{
    /// <summary>Seconds lost between two monsters of a wave.</summary>
    private const double SecondsBetweenTargets = 3d;

    /// <summary>Tells whether a floor that takes this long counts as cleared.</summary>
    /// <param name="seconds">Seconds the floor takes.</param>
    /// <param name="limit">Seconds the tower allows for a floor.</param>
    /// <returns><see langword="true"/> at or under the limit.</returns>
    public static bool IsInTime(double seconds, double limit) => seconds <= limit;

    /// <summary>Gets the seconds of a floor: its wave, or its boss, the escort and what the boss calls.</summary>
    /// <param name="hero">The hero.</param>
    /// <param name="table">The tower.</param>
    /// <param name="floor">The floor.</param>
    /// <returns>Seconds.</returns>
    public double Floor(CharacterLoadout hero, TowerTable table, int floor)
    {
        DerivedCharacterStats stats = combat.Stats(hero);
        TowerBand band = table.BandOf(floor);
        TowerHeight height = table.HeightOf(floor);
        if (!TowerRules.IsBossFloor(floor))
        {
            return height.Monsters * (this.MeanKill(hero, in stats, table, floor) + SecondsBetweenTargets);
        }

        MonsterCatalog catalog = content.Creatures.Catalog;
        MonsterDefinition boss = catalog.GetDefinition(catalog.GetIndex(band.Boss));
        ScaledMonsterStats bossStats = this.Stats(table, floor, boss, table.Boss);
        double seconds = combat.TimeToKill(hero, in stats, boss, in bossStats);

        // The escort is drawn from the band's monsters, so the mean of them stands for each.
        seconds += height.Escort * (this.MeanKill(hero, in stats, table, floor) + SecondsBetweenTargets);

        // What the boss calls is scaled by its level alone, not by the tower's own strength (ADR-095).
        foreach ((string id, int count) in BossSummons.Called(boss, seconds))
        {
            MonsterDefinition def = catalog.GetDefinition(catalog.GetIndex(id));
            ScaledMonsterStats monster = content.Scaling.ComputeInArena(TowerRules.LevelOf(floor), def);
            seconds += count * (combat.TimeToKill(hero, in stats, def, in monster) + SecondsBetweenTargets);
        }

        return seconds;
    }

    private double MeanKill(CharacterLoadout hero, in DerivedCharacterStats stats, TowerTable table, int floor)
    {
        MonsterCatalog catalog = content.Creatures.Catalog;
        TowerBand band = table.BandOf(floor);
        double seconds = 0d;
        foreach (string id in band.Monsters)
        {
            MonsterDefinition def = catalog.GetDefinition(catalog.GetIndex(id));
            ScaledMonsterStats monster = this.Stats(table, floor, def, table.Monster);
            seconds += combat.TimeToKill(hero, in stats, def, in monster);
        }

        return seconds / band.Monsters.Count;
    }

    // As TowerWaves spawns it: the tower's strength along the curve, grown above the level the curves are followed to.
    private ScaledMonsterStats Stats(TowerTable table, int floor, MonsterDefinition def, TowerStrength strength)
    {
        StatCurvesConfig curves = content.Creatures.Spawning.StatCurves;
        int level = TowerRules.LevelOf(floor);
        int curveLevel = table.CurveLevelOf(floor);
        float health = table.ScaleOf(floor, strength.Health, def.Stats.Hp, curves.Hp.Evaluate(curveLevel), curves.Hp.Evaluate(level));
        float damage = table.ScaleOf(floor, strength.Damage, def.Stats.Damage, curves.Damage.Evaluate(curveLevel), curves.Damage.Evaluate(level));
        return content.Scaling.ComputeInArena(level, def, health, damage);
    }
}
