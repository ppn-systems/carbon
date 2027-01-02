// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Carbon.Application.World.Tower;
using Carbon.Creatures;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Economy;
using Carbon.Economy.Tower;
using Carbon.Items.Tower;
using Carbon.Runtime.Configuration;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// The monsters of the tower: the health and damage they are spawned with on every floor that can be named (ADR-225 D2),
/// and that each of them exists.
/// </summary>
public sealed class TowerStrengthTests
{
    private static readonly CreatureContent s_creatures = CreatureContent.LoadDefault();
    private static readonly TowerTable s_tower = TowerWorldFixture.Economy.Tower!;

    [Fact]
    public void HealthAndDamage_AreFinite_NeverFall_AndNeverJump_FromFloorOneToTheLastNamedOne()
    {
        MonsterScaling scaling = new(s_creatures.Spawning);
        StatCurvesConfig curves = s_creatures.Spawning.StatCurves;

        // The largest step of the shipped curves: they flatten with the level, so it is the one from floor 1 to floor 2.
        // Above the top level the step is tower.json's growth, which is smaller still.
        float healthStep = curves.Hp.Evaluate(TowerRules.LevelOf(2)) / curves.Hp.Evaluate(TowerRules.LevelOf(1));
        float damageStep = curves.Damage.Evaluate(TowerRules.LevelOf(2)) / curves.Damage.Evaluate(TowerRules.LevelOf(1));
        const float Rounding = 1.00001f;

        // Past this floor the level itself is capped at what the wire names.
        int lastRising = ushort.MaxValue - TowerRules.LevelOffset;
        List<string> wrong = [];
        foreach ((string id, TowerStrength strength) in Species())
        {
            s_creatures.Catalog.TryGetIndex(id, out ushort index).Should().BeTrue(id);
            MonsterDefinition def = s_creatures.Catalog.GetDefinition(index);
            float health = 0f;
            float damage = 0f;
            for (int floor = 1; floor <= TowerRules.HighestNamedFloor && wrong.Count == 0; floor++)
            {
                (float healthScale, float damageScale) = TowerWaves.ScalesOf(s_tower, curves, def, strength, floor);
                ScaledMonsterStats stats = scaling.ComputeInArena(TowerRules.LevelOf(floor), def, healthScale, damageScale);
                bool rising = floor > 1 && floor <= lastRising;
                if (!float.IsFinite(stats.MaxHealth) || !float.IsFinite(stats.Damage))
                {
                    wrong.Add($"{id}, floor {floor}: not finite");
                }
                else if (rising && (stats.MaxHealth <= health || stats.Damage <= damage))
                {
                    wrong.Add($"{id}, floor {floor}: {stats.MaxHealth} health and {stats.Damage} damage after {health} and {damage}");
                }
                else if (floor > 1 && (stats.MaxHealth > health * healthStep * Rounding || stats.Damage > damage * damageStep * Rounding))
                {
                    wrong.Add($"{id}, floor {floor}: a jump from {health} health and {damage} damage to {stats.MaxHealth} and {stats.Damage}");
                }

                health = stats.MaxHealth;
                damage = stats.Damage;
            }
        }

        wrong.Should().BeEmpty();
    }

    [Fact]
    public void AMonsterTheCatalogueDoesNotKnow_RefusesTheServersStart_AndIsNamed()
    {
        string json = File.ReadAllText(Path.Combine(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!, TowerTable.FileName));
        TowerTable misspelt = TowerTable.LoadFromJson(
            json.Replace("\"frost_wolf\"", "\"frost_wofl\"", StringComparison.Ordinal), TowerWorldFixture.Economy.Items);

        Action start = () => ServerGameConfig.RequireKnownTowerMonsters(misspelt, s_creatures.Catalog);

        start.Should().Throw<InvalidDataException>().WithMessage("*frost_wofl*");
    }

    // Every species of every band once, each as the monster or the boss it is raised as.
    private static IEnumerable<(string Id, TowerStrength Strength)> Species() =>
        s_tower.Bands.SelectMany(static band => band.Monsters).Distinct(StringComparer.Ordinal)
            .Select(static id => (id, s_tower.Monster))
            .Concat(s_tower.Bands.Select(static band => band.Boss).Distinct(StringComparer.Ordinal).Select(static id => (id, s_tower.Boss)));
}
