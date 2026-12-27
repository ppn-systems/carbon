// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Economy.Tower;
using Carbon.Progression.Characters;

namespace Carbon.BalanceSim;

/// <summary>How long a hero needs for a floor of the challenge tower (ADR-095); the one rule for "cleared in time".</summary>
internal sealed class TowerFloorClock(BalanceContent content, CombatModel combat)
{
    /// <summary>Seconds lost between two monsters of a wave.</summary>
    private const double SecondsBetweenTargets = 3d;

    /// <summary>Tells whether a floor that takes this long counts as cleared.</summary>
    /// <param name="seconds">Seconds the floor takes.</param>
    /// <param name="limit">Seconds the tower allows for a floor.</param>
    /// <returns><see langword="true"/> at or under the limit.</returns>
    public static bool IsInTime(double seconds, double limit) => seconds <= limit;

    /// <summary>Gets the seconds of a boss floor: the boss, its escort and what it calls.</summary>
    /// <param name="hero">The hero.</param>
    /// <param name="band">Band of the floor.</param>
    /// <param name="level">Monster level of the floor.</param>
    /// <returns>Seconds.</returns>
    public double BossFloor(CharacterLoadout hero, TowerBand band, int level)
    {
        DerivedCharacterStats stats = combat.Stats(hero);
        MonsterCatalog catalog = content.Creatures.Catalog;
        MonsterDefinition boss = catalog.GetDefinition(catalog.GetIndex(band.Boss));
        ScaledMonsterStats bossStats = combat.Monster(boss, level, isNight: false, MonsterRank.Boss);
        double seconds = combat.TimeToKill(hero, in stats, boss, in bossStats) * band.HealthScale;

        // The escort is drawn from the band's monsters, so the mean of them stands for each.
        seconds += band.BossEscort * (this.MeanKill(hero, in stats, band, level) + SecondsBetweenTargets);

        foreach ((string id, int count) in BossSummons.Called(boss, seconds))
        {
            MonsterDefinition def = catalog.GetDefinition(catalog.GetIndex(id));
            ScaledMonsterStats monster = combat.Monster(def, level, isNight: false, MonsterRank.Normal);
            seconds += count * (combat.TimeToKill(hero, in stats, def, in monster) + SecondsBetweenTargets);
        }

        return seconds;
    }

    /// <summary>Gets the seconds of a floor without a boss: its wave.</summary>
    /// <param name="hero">The hero.</param>
    /// <param name="band">Band of the floor.</param>
    /// <param name="level">Monster level of the floor.</param>
    /// <returns>Seconds.</returns>
    public double WaveFloor(CharacterLoadout hero, TowerBand band, int level)
    {
        DerivedCharacterStats stats = combat.Stats(hero);
        return band.Count * (this.MeanKill(hero, in stats, band, level) + SecondsBetweenTargets);
    }

    private double MeanKill(CharacterLoadout hero, in DerivedCharacterStats stats, TowerBand band, int level)
    {
        MonsterCatalog catalog = content.Creatures.Catalog;
        double seconds = 0d;
        foreach (string id in band.Monsters)
        {
            MonsterDefinition def = catalog.GetDefinition(catalog.GetIndex(id));
            ScaledMonsterStats monster = combat.Monster(def, level, isNight: false, MonsterRank.Normal);
            seconds += combat.TimeToKill(hero, in stats, def, in monster);
        }

        return seconds / band.Monsters.Count;
    }
}
