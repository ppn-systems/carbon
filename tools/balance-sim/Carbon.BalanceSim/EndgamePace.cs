// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Entities;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Items.Enhancement;
using Carbon.Progression.Characters;

namespace Carbon.BalanceSim;

/// <summary>
/// The play time between two Power thresholds above the kill-by-kill run, stage by stage: at each stage a hero in a maxed
/// top kit with that stage's Power hunts the monsters of that stage, with the ranks the run rolls, paid as every kill is
/// (<see cref="KillPower"/>).
/// </summary>
internal sealed class EndgamePace(BalanceContent content, BalanceProfile profile, CombatModel combat, BuildSearch search, KillPower killPower, int topGearTier)
{
    private readonly LandSpawns _spawns = new(content, combat);
    private readonly Dictionary<int, double> _powerPerHour = [];

    /// <summary>Gets the hours from <paramref name="fromPower"/> to <paramref name="toPower"/>.</summary>
    /// <param name="fromPower">Power at the start.</param>
    /// <param name="toPower">Power to reach.</param>
    /// <returns>Play hours.</returns>
    public double Hours(ulong fromPower, ulong toPower)
    {
        PowerStageCurve curve = content.Progression.StagePower;
        double hours = 0d;
        ulong power = fromPower;
        while (power < toPower)
        {
            int stage = curve.GetEquivalentStage(power);
            ulong next = Math.Min(toPower, Math.Max(power + 1UL, curve.GetStagePowerThreshold(stage + 1)));
            hours += (next - power) / this.PowerPerHour(stage);
            power = next;
        }

        return hours;
    }

    /// <summary>Gets the kills the hours of one stage are counted on.</summary>
    /// <param name="stage">The stage.</param>
    /// <returns>One entry per monster, rank and time of day.</returns>
    public IReadOnlyList<EndgameKill> Kills(int stage)
    {
        CharacterLoadout hero = search.Dress(
            topGearTier,
            stage,
            ItemEnhancementPolicy.MaxUpgradeLevel,
            enchant: true,
            explicitPower: content.Progression.StagePower.GetStagePowerThreshold(stage));
        DerivedCharacterStats stats = combat.Stats(hero);

        List<EndgameKill> kills = [];
        foreach (bool isNight in new[] { false, true })
        {
            foreach ((MonsterDefinition def, MonsterRank rank, double chance) in _spawns.Odds(stage, isNight))
            {
                ScaledMonsterStats monster = combat.Monster(def, stage, isNight, rank);
                double seconds = (combat.TimeToKill(hero, in stats, def, in monster) + profile.SecondsBetweenKills) / profile.CombatShare;
                kills.Add(new EndgameKill(monster, rank, isNight, chance, killPower.Of(in monster, rank, isNight, stage), seconds));
            }
        }

        return kills;
    }

    private double PowerPerHour(int stage)
    {
        if (_powerPerHour.TryGetValue(stage, out double known))
        {
            return known;
        }

        double power = 0d;
        double seconds = 0d;
        foreach (EndgameKill kill in this.Kills(stage))
        {
            double weight = kill.Chance * (kill.IsNight ? profile.NightShare : 1d - profile.NightShare);
            power += weight * kill.Power;
            seconds += weight * kill.Seconds;
        }

        double perHour = Math.Max(1d, power / seconds * 3600d);
        _powerPerHour[stage] = perHour;
        return perHour;
    }
}
