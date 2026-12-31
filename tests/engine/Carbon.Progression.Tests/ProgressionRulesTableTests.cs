// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Carbon.Contracts.Entities.Growth;
using Carbon.Progression.Characters;
using Carbon.Progression.Config;
using FluentAssertions;
using Xunit;

namespace Carbon.Progression.Tests;

/// <summary>
/// The values the shipped <c>progression.json</c> gives through every rule over it, as a table: a rule that changes its
/// answer shows here, wherever the rule stands.
/// </summary>
public sealed class ProgressionRulesTableTests
{
    private static readonly ProgressionConfig s_config = ProgressionConfig.LoadShippedDefaults();

    private static readonly (float Damage, bool Killed)[] s_hits =
        [(0f, false), (0.3f, false), (0.3f, false), (7f, false), (250f, false), (90f, true), (90f, true)];

    [Fact]
    public void StagePower_ForManyStagesAndPowers_IsTheTable()
    {
        StringBuilder table = new();
        foreach (int stage in new[] { -1, 0, 1, 2, 3, 5, 10, 25, 50, 75, 98, 99, 100, 101, 120, 200, 65535 })
        {
            table.Append(CultureInfo.InvariantCulture, $"stage {stage} power {s_config.StagePower.GetStagePowerThreshold(stage)}").Append('\n');
        }

        ulong second = s_config.StagePower.GetStagePowerThreshold(2);
        ulong top = s_config.StagePower.GetStagePowerThreshold(99);
        foreach (ulong power in new[]
        {
            0UL, 100UL, 101UL, second - 1UL, second, second + 1UL, 1_000UL, 10_000UL, 250_000UL, 1_000_000UL, 100_000_000UL,
            top - 1UL, top, top + 1UL, s_config.StagePower.GetStagePowerThreshold(120), 10_000_000_000_000UL, ulong.MaxValue,
        })
        {
            table.Append(CultureInfo.InvariantCulture, $"power {power} stage {s_config.StagePower.GetEquivalentStage(power)}").Append('\n');
        }

        table.ToString().Should().Be(StageTable);
    }

    [Fact]
    public void KillReward_ForRanksAndLevelDifferences_IsTheTable()
    {
        StringBuilder table = new();
        foreach ((float health, int level) in new[] { (0f, 0), (30f, 1), (120f, 5), (900f, 25), (6_000f, 60), (80_000f, 99), (5_000_000f, 140) })
        {
            foreach (float rank in new[] { 1f, 1.5f, 2.2f, 12f })
            {
                ulong day = s_config.KillReward.ComputeRankedKillReward(health, level, rank, false);
                ulong night = s_config.KillReward.ComputeRankedKillReward(health, level, rank, true);
                table.Append(CultureInfo.InvariantCulture, $"health {health} level {level} rank {rank} day {day} night {night}\n");
            }
        }

        foreach (int delta in new[] { -90, -40, -15, -11, -10, -9, -5, -1, 0, 1, 3, 10, 40 })
        {
            int stage = 95;
            int level = stage + delta;
            table.Append(CultureInfo.InvariantCulture, $"delta {delta} multiplier {s_config.KillReward.GetStageMultiplier(level, stage)} ")
                .Append(CultureInfo.InvariantCulture, $"of 0 {s_config.KillReward.ScaleKillReward(0UL, level, stage)} ")
                .Append(CultureInfo.InvariantCulture, $"of 1 {s_config.KillReward.ScaleKillReward(1UL, level, stage)} ")
                .Append(CultureInfo.InvariantCulture, $"of 997 {s_config.KillReward.ScaleKillReward(997UL, level, stage)}\n");
        }

        foreach ((int monster, int stage) in new[] { (30, 30), (36, 30), (30, 70), (1, 99) })
        {
            ulong granted = 0UL;
            float pending = 0f;
            table.Append(CultureInfo.InvariantCulture, $"hits level {monster} stage {stage}:");
            foreach ((float damage, bool killed) in s_hits)
            {
                ulong paid = s_config.KillReward.ComputeHitReward(200UL, 500f, monster, stage, new LandedHit(damage, killed), ref granted, ref pending);
                table.Append(CultureInfo.InvariantCulture, $" {paid}/{granted}/{pending:0.####}");
            }

            table.Append('\n');
        }

        table.ToString().Should().Be(KillTable);
    }

    [Fact]
    public void AttributeSteps_InEveryRealm_AreTheTable()
    {
        StringBuilder table = new();
        for (int i = 0; i <= (int)PrimaryAttributeId.Agility; i++)
        {
            PrimaryAttributeId attribute = (PrimaryAttributeId)i;
            AttributeCostConfig curve = s_config.AttributeSteps.GetAttributeCost(attribute);
            table.Append(CultureInfo.InvariantCulture, $"{attribute} cost10 {curve.ComputeBatchCost(0U, 10U)}\n");
            foreach (PowerRealmTierConfig realm in s_config.PowerRealms.Tiers)
            {
                uint max = s_config.AttributeSteps.GetEffectiveMaxSteps(attribute, realm.MinPower);
                uint held = max == 0U ? 3000U : max;
                table.Append(CultureInfo.InvariantCulture, $"  realm {realm.Tier} max {max} ")
                    .Append(CultureInfo.InvariantCulture, $"rest {s_config.AttributeSteps.GetRemainingSteps(attribute, 1U, realm.MinPower)} ")
                    .Append(CultureInfo.InvariantCulture, $"over {s_config.AttributeSteps.GetRemainingSteps(attribute, held + 1U, realm.MinPower)} ")
                    .Append(CultureInfo.InvariantCulture, $"asks {Asks(attribute, held, realm)} {Asks(attribute, 0U, realm)}\n");
            }
        }

        foreach ((string name, CharacterProgressionState state) in Characters())
        {
            table.Append(CultureInfo.InvariantCulture, $"{name} spent {s_config.AttributeSteps.ComputeTotalSpentPotential(state.AttributePoints)}").Append('\n');
        }

        table.ToString().Should().Be(AttributeTable);
    }

    [Fact]
    public void StatsAndDefence_OfSeveralCharacters_AreTheTable()
    {
        StringBuilder table = new();
        StatBlock race = new() { MaxHealth = 12f, Attack = -0.05f, CritChance = 0.01f, MoveSpeed = 0.03f };
        GearStatBonus gear = new(120f, 40f, 75f, 0.04f, 0.05f, 0.1f) { MaxHealthBonus = 0.15f, MaxManaBonus = 0.2f, DamageBonus = 0.12f };
        GearStatBonus heavy = new(9_000f, 4_000f, 100_000f, 2f, 3f, 4f) { MaxHealthBonus = 1f };
        foreach ((string name, CharacterProgressionState state) in Characters())
        {
            foreach ((string worn, GearStatBonus bonus, StatBlock? modifiers) in new[]
            {
                ("bare", default, null), ("geared", gear, race), ("heavy", heavy, null),
            })
            {
                DerivedCharacterStats stats = CharacterStatCalculator.ComputeFromGear(s_config, state, in bonus, modifiers);
                table.Append(CultureInfo.InvariantCulture, $"{name} {worn}\n")
                    .Append(CultureInfo.InvariantCulture, $"  health {stats.MaxHealth} mana {stats.MaxMana} stamina {stats.MaxStamina} ")
                    .Append(CultureInfo.InvariantCulture, $"defense {stats.Defense} resist {stats.MagicResist} evasion {stats.Evasion}\n")
                    .Append(CultureInfo.InvariantCulture, $"  attack {stats.AttackMultiplier} spell {stats.SpellPowerMultiplier} ")
                    .Append(CultureInfo.InvariantCulture, $"move {stats.MoveSpeedMultiplier} swing {stats.AttackSpeedMultiplier} ")
                    .Append(CultureInfo.InvariantCulture, $"crit {stats.CritChance} of {stats.CritDamage} bonus {stats.DamageBonus}\n")
                    .Append(CultureInfo.InvariantCulture, $"  regen {stats.HealthRegenPerSecond} mana {stats.ManaRegenPerSecond}\n");
                foreach (int attacker in new[] { 1, 30, 99 })
                {
                    float physical = s_config.Mitigation.Mitigate(1000f, DamageKind.Physical, in stats, attacker);
                    float magical = s_config.Mitigation.Mitigate(1000f, DamageKind.Magical, in stats, attacker);
                    float small = s_config.Mitigation.Mitigate(0.4f, DamageKind.Physical, in stats, attacker);
                    table.Append(CultureInfo.InvariantCulture, $"  at {attacker} physical {physical} magical {magical} small {small} ")
                        .Append(CultureInfo.InvariantCulture, $"evasion {s_config.Mitigation.GetEvasionChance(in stats, attacker)}\n");
                }
            }
        }

        table.ToString().Should().Be(StatTable);
    }

    private static string Asks(PrimaryAttributeId attribute, uint held, PowerRealmTierConfig realm) =>
        s_config.AttributeSteps.ResolveRequiredRealmForMoreSteps(attribute, held, realm.MinPower)?.Tier.ToString(CultureInfo.InvariantCulture) ?? "-";

    private static IEnumerable<(string Name, CharacterProgressionState State)> Characters()
    {
        yield return ("new", new CharacterProgressionState());

        CharacterProgressionState fighter = new();
        fighter.SetAttribute(PrimaryAttributeId.MaxHealth, 25U);
        fighter.SetAttribute(PrimaryAttributeId.Attack, 40U);
        fighter.SetAttribute(PrimaryAttributeId.Defense, 30U);
        fighter.SetAttribute(PrimaryAttributeId.MaxStamina, 4U);
        yield return ("fighter", fighter);

        CharacterProgressionState master = new();
        for (int i = 0; i <= (int)PrimaryAttributeId.Agility; i++)
        {
            master.SetAttribute((PrimaryAttributeId)i, i is (int)PrimaryAttributeId.MaxStamina or (int)PrimaryAttributeId.Critical or (int)PrimaryAttributeId.Agility ? 20U : 900U);
        }

        yield return ("master", master);
    }

    private const string StageTable =
        """
        stage -1 power 100
        stage 0 power 100
        stage 1 power 100
        stage 2 power 550
        stage 3 power 1177
        stage 5 power 3271
        stage 10 power 16975
        stage 25 power 210309
        stage 50 power 2027850
        stage 75 power 8034635
        stage 98 power 21952518
        stage 99 power 22822518
        stage 100 power 23849531
        stage 101 power 24922760
        stage 120 power 57518249
        stage 200 power 1945847915
        stage 65535 power 18446744073709551615
        power 0 stage 1
        power 100 stage 1
        power 101 stage 1
        power 549 stage 1
        power 550 stage 2
        power 551 stage 2
        power 1000 stage 2
        power 10000 stage 8
        power 250000 stage 26
        power 1000000 stage 40
        power 100000000 stage 132
        power 22822517 stage 98
        power 22822518 stage 99
        power 22822519 stage 99
        power 57518249 stage 119
        power 10000000000000 stage 394
        power 18446744073709551615 stage 721

        """;
    private const string KillTable =
        """
        health 0 level 0 rank 1 day 25 night 34
        health 0 level 0 rank 1.5 day 38 night 51
        health 0 level 0 rank 2.2 day 55 night 75
        health 0 level 0 rank 12 day 300 night 408
        health 30 level 1 rank 1 day 25 night 34
        health 30 level 1 rank 1.5 day 38 night 51
        health 30 level 1 rank 2.2 day 55 night 75
        health 30 level 1 rank 12 day 300 night 408
        health 120 level 5 rank 1 day 74 night 100
        health 120 level 5 rank 1.5 day 111 night 150
        health 120 level 5 rank 2.2 day 163 night 220
        health 120 level 5 rank 12 day 888 night 1200
        health 900 level 25 rank 1 day 505 night 682
        health 900 level 25 rank 1.5 day 758 night 1023
        health 900 level 25 rank 2.2 day 1111 night 1500
        health 900 level 25 rank 12 day 6060 night 8184
        health 6000 level 60 rank 1 day 2940 night 3969
        health 6000 level 60 rank 1.5 day 4410 night 5954
        health 6000 level 60 rank 2.2 day 6468 night 8732
        health 6000 level 60 rank 12 day 35280 night 47628
        health 80000 level 99 rank 1 day 36396 night 49135
        health 80000 level 99 rank 1.5 day 54594 night 73702
        health 80000 level 99 rank 2.2 day 80071 night 108097
        health 80000 level 99 rank 12 day 436752 night 589620
        health 5000000 level 140 rank 1 day 2250560 night 3038256
        health 5000000 level 140 rank 1.5 day 3375840 night 4557384
        health 5000000 level 140 rank 2.2 day 4951232 night 6684163
        health 5000000 level 140 rank 12 day 27006720 night 36459072
        delta -90 multiplier 0 of 0 0 of 1 1 of 997 1
        delta -40 multiplier 0 of 0 0 of 1 1 of 997 1
        delta -15 multiplier 0 of 0 0 of 1 1 of 997 1
        delta -11 multiplier 0.28000003 of 0 0 of 1 1 of 997 279
        delta -10 multiplier 0.40000004 of 0 0 of 1 1 of 997 399
        delta -9 multiplier 0.52 of 0 0 of 1 1 of 997 518
        delta -5 multiplier 1 of 0 0 of 1 1 of 997 997
        delta -1 multiplier 1 of 0 0 of 1 1 of 997 997
        delta 0 multiplier 1 of 0 0 of 1 1 of 997 997
        delta 1 multiplier 1.05 of 0 0 of 1 1 of 997 1047
        delta 3 multiplier 1.15 of 0 0 of 1 1 of 997 1147
        delta 10 multiplier 1.25 of 0 0 of 1 1 of 997 1246
        delta 40 multiplier 1.25 of 0 0 of 1 1 of 997 1246
        hits level 30 stage 30: 0/0/0 0/0/0.12 0/0/0.24 3/3/0.04 100/103/0.04 97/200/0 0/200/0
        hits level 36 stage 30: 0/0/0 0/0/0.12 0/0/0.24 4/3/0.04 125/103/0.04 121/200/0 0/200/0
        hits level 30 stage 70: 0/0/0 0/0/0 0/0/0 0/0/0 0/0/0 1/200/0 0/200/0
        hits level 1 stage 99: 0/0/0 0/0/0 0/0/0 0/0/0 0/0/0 1/200/0 0/200/0

        """;
    private const string AttributeTable =
        """
        MaxHealth cost10 3145
          realm 1 max 25 rest 24 over 0 asks 2 -
          realm 2 max 50 rest 49 over 0 asks 3 -
          realm 3 max 80 rest 79 over 0 asks 4 -
          realm 4 max 120 rest 119 over 0 asks 5 -
          realm 5 max 180 rest 179 over 0 asks 6 -
          realm 6 max 260 rest 259 over 0 asks 7 -
          realm 7 max 360 rest 359 over 0 asks 8 -
          realm 8 max 500 rest 499 over 0 asks 9 -
          realm 9 max 700 rest 699 over 0 asks 10 -
          realm 10 max 1000 rest 999 over 0 asks 11 -
          realm 11 max 1500 rest 1499 over 0 asks 12 -
          realm 12 max 0 rest 4294967295 over 4294967295 asks - -
        MaxMana cost10 3145
          realm 1 max 25 rest 24 over 0 asks 2 -
          realm 2 max 50 rest 49 over 0 asks 3 -
          realm 3 max 80 rest 79 over 0 asks 4 -
          realm 4 max 120 rest 119 over 0 asks 5 -
          realm 5 max 180 rest 179 over 0 asks 6 -
          realm 6 max 260 rest 259 over 0 asks 7 -
          realm 7 max 360 rest 359 over 0 asks 8 -
          realm 8 max 500 rest 499 over 0 asks 9 -
          realm 9 max 700 rest 699 over 0 asks 10 -
          realm 10 max 1000 rest 999 over 0 asks 11 -
          realm 11 max 1500 rest 1499 over 0 asks 12 -
          realm 12 max 0 rest 4294967295 over 4294967295 asks - -
        Attack cost10 20460
          realm 1 max 25 rest 24 over 0 asks 2 -
          realm 2 max 50 rest 49 over 0 asks 3 -
          realm 3 max 80 rest 79 over 0 asks 4 -
          realm 4 max 120 rest 119 over 0 asks 5 -
          realm 5 max 180 rest 179 over 0 asks 6 -
          realm 6 max 260 rest 259 over 0 asks 7 -
          realm 7 max 360 rest 359 over 0 asks 8 -
          realm 8 max 500 rest 499 over 0 asks 9 -
          realm 9 max 700 rest 699 over 0 asks 10 -
          realm 10 max 1000 rest 999 over 0 asks 11 -
          realm 11 max 1500 rest 1499 over 0 asks 12 -
          realm 12 max 0 rest 4294967295 over 4294967295 asks - -
        SpellPower cost10 20460
          realm 1 max 25 rest 24 over 0 asks 2 -
          realm 2 max 50 rest 49 over 0 asks 3 -
          realm 3 max 80 rest 79 over 0 asks 4 -
          realm 4 max 120 rest 119 over 0 asks 5 -
          realm 5 max 180 rest 179 over 0 asks 6 -
          realm 6 max 260 rest 259 over 0 asks 7 -
          realm 7 max 360 rest 359 over 0 asks 8 -
          realm 8 max 500 rest 499 over 0 asks 9 -
          realm 9 max 700 rest 699 over 0 asks 10 -
          realm 10 max 1000 rest 999 over 0 asks 11 -
          realm 11 max 1500 rest 1499 over 0 asks 12 -
          realm 12 max 0 rest 4294967295 over 4294967295 asks - -
        Defense cost10 8260
          realm 1 max 25 rest 24 over 0 asks 2 -
          realm 2 max 50 rest 49 over 0 asks 3 -
          realm 3 max 80 rest 79 over 0 asks 4 -
          realm 4 max 120 rest 119 over 0 asks 5 -
          realm 5 max 180 rest 179 over 0 asks 6 -
          realm 6 max 260 rest 259 over 0 asks 7 -
          realm 7 max 360 rest 359 over 0 asks 8 -
          realm 8 max 500 rest 499 over 0 asks 9 -
          realm 9 max 700 rest 699 over 0 asks 10 -
          realm 10 max 1000 rest 999 over 0 asks 11 -
          realm 11 max 1500 rest 1499 over 0 asks 12 -
          realm 12 max 0 rest 4294967295 over 4294967295 asks - -
        MagicResist cost10 8260
          realm 1 max 25 rest 24 over 0 asks 2 -
          realm 2 max 50 rest 49 over 0 asks 3 -
          realm 3 max 80 rest 79 over 0 asks 4 -
          realm 4 max 120 rest 119 over 0 asks 5 -
          realm 5 max 180 rest 179 over 0 asks 6 -
          realm 6 max 260 rest 259 over 0 asks 7 -
          realm 7 max 360 rest 359 over 0 asks 8 -
          realm 8 max 500 rest 499 over 0 asks 9 -
          realm 9 max 700 rest 699 over 0 asks 10 -
          realm 10 max 1000 rest 999 over 0 asks 11 -
          realm 11 max 1500 rest 1499 over 0 asks 12 -
          realm 12 max 0 rest 4294967295 over 4294967295 asks - -
        MaxStamina cost10 355500
          realm 1 max 2 rest 1 over 0 asks 2 -
          realm 2 max 4 rest 3 over 0 asks 3 -
          realm 3 max 6 rest 5 over 0 asks 4 -
          realm 4 max 8 rest 7 over 0 asks 5 -
          realm 5 max 10 rest 9 over 0 asks 6 -
          realm 6 max 12 rest 11 over 0 asks 7 -
          realm 7 max 14 rest 13 over 0 asks 8 -
          realm 8 max 16 rest 15 over 0 asks 9 -
          realm 9 max 18 rest 17 over 0 asks 10 -
          realm 10 max 19 rest 18 over 0 asks 11 -
          realm 11 max 20 rest 19 over 0 asks - -
          realm 12 max 20 rest 19 over 0 asks - -
        Critical cost10 2180000
          realm 1 max 2 rest 1 over 0 asks 2 -
          realm 2 max 4 rest 3 over 0 asks 3 -
          realm 3 max 6 rest 5 over 0 asks 4 -
          realm 4 max 8 rest 7 over 0 asks 5 -
          realm 5 max 10 rest 9 over 0 asks 6 -
          realm 6 max 12 rest 11 over 0 asks 7 -
          realm 7 max 14 rest 13 over 0 asks 8 -
          realm 8 max 16 rest 15 over 0 asks 9 -
          realm 9 max 18 rest 17 over 0 asks 10 -
          realm 10 max 19 rest 18 over 0 asks 11 -
          realm 11 max 20 rest 19 over 0 asks - -
          realm 12 max 20 rest 19 over 0 asks - -
        Agility cost10 1497500
          realm 1 max 2 rest 1 over 0 asks 2 -
          realm 2 max 4 rest 3 over 0 asks 3 -
          realm 3 max 6 rest 5 over 0 asks 4 -
          realm 4 max 8 rest 7 over 0 asks 5 -
          realm 5 max 10 rest 9 over 0 asks 6 -
          realm 6 max 12 rest 11 over 0 asks 7 -
          realm 7 max 14 rest 13 over 0 asks 8 -
          realm 8 max 16 rest 15 over 0 asks 9 -
          realm 9 max 18 rest 17 over 0 asks 10 -
          realm 10 max 19 rest 18 over 0 asks 11 -
          realm 11 max 20 rest 19 over 0 asks - -
          realm 12 max 20 rest 19 over 0 asks - -
        new spent 0
        fighter spent 677220
        master spent 11953902700

        """;
    private const string StatTable =
        """
        new bare
          health 100 mana 80 stamina 100 defense 2 resist 1 evasion 0
          attack 1 spell 1 move 1 swing 1 crit 0 of 1.5 bonus 0
          regen 4.75 mana 7.2
          at 1 physical 964.9123 magical 982.1429 small 1 evasion 0
          at 30 physical 990.099 magical 995.02484 small 1 evasion 0
          at 99 physical 996.3437 magical 998.16846 small 1 evasion 0
        new geared
          health 266.8 mana 144 stamina 100 defense 77 resist 38.5 evasion 0
          attack 0.95 spell 1 move 1.13 swing 1.05 crit 0.049999997 of 1.5 bonus 0.12
          regen 7.6689997 mana 8.16
          at 1 physical 416.6667 magical 588.2352 small 1 evasion 0
          at 30 physical 722.0217 magical 838.5744 small 1 evasion 0
          at 99 physical 876.2058 magical 934.01886 small 1 evasion 0
        new heavy
          health 18200 mana 4080 stamina 100 defense 100002 resist 50001 evasion 0
          attack 1 spell 1 move 1.4 swing 1.5 crit 0.5 of 1.5 bonus 0
          regen 321.5 mana 67.2
          at 1 physical 250 magical 250 small 1 evasion 0
          at 30 physical 250 magical 250 small 1 evasion 0
          at 99 physical 250 magical 250 small 1 evasion 0
        fighter bare
          health 700 mana 80 stamina 140 defense 62 resist 1 evasion 0
          attack 2.1999998 spell 1 move 1 swing 1 crit 0 of 1.5 bonus 0
          regen 15.25 mana 7.2
          at 1 physical 470.08545 magical 982.1429 small 1 evasion 0
          at 30 physical 763.35876 magical 995.02484 small 1 evasion 0
          at 99 physical 897.85834 magical 998.16846 small 1 evasion 0
        fighter geared
          health 956.8 mana 144 stamina 140 defense 137 resist 38.5 evasion 0
          attack 2.1499999 spell 1 move 1.13 swing 1.05 crit 0.049999997 of 1.5 bonus 0.12
          regen 19.744 mana 8.16
          at 1 physical 286.4583 magical 588.2352 small 1 evasion 0
          at 30 physical 593.47174 magical 838.5744 small 1 evasion 0
          at 99 physical 799.12024 magical 934.01886 small 1 evasion 0
        fighter heavy
          health 19400 mana 4080 stamina 140 defense 100062 resist 50001 evasion 0
          attack 2.1999998 spell 1 move 1.4 swing 1.5 crit 0.5 of 1.5 bonus 0
          regen 342.5 mana 67.2
          at 1 physical 250 magical 250 small 1 evasion 0
          at 30 physical 250 magical 250 small 1 evasion 0
          at 99 physical 250 magical 250 small 1 evasion 0
        master bare
          health 21700 mana 18080 stamina 300 defense 1802 resist 1801 evasion 40
          attack 28 spell 28 move 1.15 swing 1.2 crit 0.19999999 of 2.1 bonus 0
          regen 382.75 mana 277.19998
          at 1 physical 250 magical 250 small 1 evasion 0.28169015
          at 30 physical 250 magical 250 small 1 evasion 0.2
          at 99 physical 250 magical 250 small 1 evasion 0.1183432
        master geared
          health 25106.799 mana 21744 stamina 300 defense 1877 resist 1838.5 evasion 40
          attack 27.95 spell 28 move 1.28 swing 1.25 crit 0.25 of 2.1 bonus 0.12
          regen 442.369 mana 332.16
          at 1 physical 250 magical 250 small 1 evasion 0.28169015
          at 30 physical 250 magical 250 small 1 evasion 0.2
          at 99 physical 250 magical 250 small 1 evasion 0.1183432
        master heavy
          health 61400 mana 22080 stamina 300 defense 101802 resist 51801 evasion 40
          attack 28 spell 28 move 1.4 swing 1.5 crit 0.5 of 2.1 bonus 0
          regen 1077.5 mana 337.19998
          at 1 physical 250 magical 250 small 1 evasion 0.28169015
          at 30 physical 250 magical 250 small 1 evasion 0.2
          at 99 physical 250 magical 250 small 1 evasion 0.1183432

        """;
}
